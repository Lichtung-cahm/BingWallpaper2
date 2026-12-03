using Newtonsoft.Json;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BingWallpaper.Core
{
    public sealed class WallpaperControls
    {
        private const string MutexName = @"Local\BingWallpaper2.WallpaperControls";
        private const uint GetWallpaperAction = 0x73;
        private const uint SetWallpaperAction = 0x14;
        private const uint UpdateProfileAndNotify = 0x03;
        private readonly string directory;
        private readonly string statePath;
        private readonly Func<string> getWallpaper;
        private readonly Action<string> setWallpaper;

        internal WallpaperControls(string directory)
            : this(directory, ReadDesktopWallpaper, SetDesktopWallpaper)
        {
        }

        internal WallpaperControls(string directory, Func<string> getWallpaper, Action<string> setWallpaper)
        {
            this.directory = directory;
            statePath = Path.Combine(directory, "WallpaperState.json");
            this.getWallpaper = getWallpaper;
            this.setWallpaper = setWallpaper;
        }

        public (bool paused, bool pinned, bool canUndo, DateTimeOffset? lastChange) GetStatus()
        {
            return WithState(state => (state.Paused, state.Pinned, FindSnapshot(state.Previous) != null, state.LastChange));
        }

        public bool TogglePause()
        {
            return WithState(state =>
            {
                state.Paused = !state.Paused;
                SaveState(state);
                return state.Paused;
            });
        }

        public bool TogglePin()
        {
            return WithState(state =>
            {
                state.Pinned = !state.Pinned;
                SaveState(state);
                return state.Pinned;
            });
        }

        internal bool AutomaticAllowed => WithState(state => !state.Paused && !state.Pinned);

        internal bool Apply(string path, bool automatic = false, bool? pin = null)
        {
            return WithState(state =>
            {
                if (automatic && (state.Paused || state.Pinned))
                    return false;

                var current = getWallpaper();
                bool sameImage = string.Equals(current, path, StringComparison.OrdinalIgnoreCase);
                var previousBackup = state.Previous;
                var previousRestore = state.Restored;
                string newBackup = sameImage ? null : SaveSnapshot(current);

                if (!sameImage)
                {
                    state.Previous = newBackup;
                    state.Restored = null;
                }
                state.Pinned = pin ?? state.Pinned;
                state.LastChange = DateTimeOffset.Now;

                try
                {
                    SaveState(state, () => setWallpaper(path));
                }
                catch
                {
                    DeleteSnapshot(newBackup);
                    throw;
                }

                if (!sameImage)
                {
                    DeleteSnapshot(previousBackup);
                    DeleteSnapshot(previousRestore);
                }
                return true;
            });
        }

        public bool Undo()
        {
            return WithState(state =>
            {
                var path = FindSnapshot(state.Previous);
                if (path == null)
                    return false;

                var oldRestore = state.Restored;
                state.Restored = state.Previous;
                state.Previous = null;
                state.LastChange = DateTimeOffset.Now;
                SaveState(state, () => setWallpaper(path));
                DeleteSnapshot(oldRestore);
                return true;
            });
        }

        private T WithState<T>(Func<State, T> operation)
        {
            using (var mutex = new Mutex(false, MutexName))
            {
                try
                {
                    if (!mutex.WaitOne(TimeSpan.FromSeconds(5)))
                        throw new TimeoutException("Wallpaper state is busy.");
                }
                catch (AbandonedMutexException)
                {
                    // 文件通过原子替换保存，可以继续读取已提交状态。
                }

                try
                {
                    var state = File.Exists(statePath)
                        ? JsonConvert.DeserializeObject<State>(File.ReadAllText(statePath))
                        : new State();
                    return operation(state ?? throw new InvalidDataException("Wallpaper state is empty."));
                }
                finally
                {
                    mutex.ReleaseMutex();
                }
            }
        }

        private void SaveState(State state, Action apply = null)
        {
            Directory.CreateDirectory(directory);
            var temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporary, JsonConvert.SerializeObject(state));
                apply?.Invoke();
                if (File.Exists(statePath))
                    File.Replace(temporary, statePath, null);
                else
                    File.Move(temporary, statePath);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private string SaveSnapshot(string current)
        {
            if (string.IsNullOrWhiteSpace(current) || !File.Exists(current))
                return null;

            var extension = Path.GetExtension(current);
            var name = "previous-" + Guid.NewGuid().ToString("N") + (extension.Length == 0 ? ".jpg" : extension);
            try
            {
                Directory.CreateDirectory(directory);
                using (var original = File.Open(current, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var copy = File.Create(Path.Combine(directory, name)))
                    original.CopyTo(copy);
                return name;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                DeleteSnapshot(name);
                CoreEngine.Current.Logger.Warn(ex, "保存上一张壁纸失败");
                return null;
            }
        }

        private string FindSnapshot(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("previous-", StringComparison.Ordinal) ||
                !string.Equals(Path.GetFileName(name), name, StringComparison.Ordinal))
                return null;

            var path = Path.Combine(directory, name);
            return File.Exists(path) ? path : null;
        }

        private void DeleteSnapshot(string name)
        {
            var path = FindSnapshot(name);
            if (path == null)
                return;
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                CoreEngine.Current.Logger.Warn(ex, "清理壁纸备份失败");
            }
        }

        private static string ReadDesktopWallpaper()
        {
            var path = new StringBuilder(260);
            return GetSystemWallpaper(GetWallpaperAction, (uint)path.Capacity, path, 0) ? path.ToString() : null;
        }

        private static void SetDesktopWallpaper(string path)
        {
            if (!SetSystemWallpaper(SetWallpaperAction, 0, path, UpdateProfileAndNotify))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemWallpaper(uint action, uint parameter, StringBuilder path, uint flags);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetSystemWallpaper(uint action, uint parameter, string path, uint flags);

        private sealed class State
        {
            public bool Paused { get; set; }
            public bool Pinned { get; set; }
            public string Previous { get; set; }
            public string Restored { get; set; }
            public DateTimeOffset? LastChange { get; set; }
        }
    }
}
