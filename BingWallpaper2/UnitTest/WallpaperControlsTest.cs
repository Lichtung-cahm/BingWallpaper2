using System;
using System.IO;
using BingWallpaper.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTest
{
    [TestClass]
    public class WallpaperControlsTest
    {
        [TestMethod]
        public void PauseAndPinAreIndependentAcrossRestarts()
        {
            WithStateDirectory(directory =>
            {
                string current = null;
                var controls = new WallpaperControls(directory, () => current, path => current = path);
                Assert.IsTrue(controls.AutomaticAllowed);

                Assert.IsTrue(controls.TogglePause());
                Assert.IsFalse(controls.Apply("today.jpg", automatic: true));
                Assert.IsNull(current);
                Assert.IsTrue(controls.Apply("favorite.jpg", pin: true));

                var reopened = new WallpaperControls(directory, () => current, path => current = path);
                Assert.IsTrue(reopened.GetStatus().paused);
                Assert.IsTrue(reopened.GetStatus().pinned);
                Assert.IsFalse(reopened.TogglePause());
                Assert.IsFalse(reopened.Apply("today.jpg", automatic: true));
                Assert.AreEqual("favorite.jpg", current);
                Assert.IsFalse(reopened.TogglePin());
                Assert.IsTrue(reopened.Apply("today.jpg", automatic: true));
                Assert.AreEqual("today.jpg", current);
            });
        }

        [TestMethod]
        public void UndoRestoresSnapshotOnceEvenIfWindowsReplacedTheOriginal()
        {
            WithStateDirectory(directory =>
            {
                string original = Path.Combine(directory, "before.jpg");
                string next = Path.Combine(directory, "next.jpg");
                File.WriteAllText(original, "previous wallpaper");
                File.WriteAllText(next, "current wallpaper");
                string current = original;
                var controls = new WallpaperControls(directory, () => current, path => current = path);

                Assert.IsTrue(controls.Apply(next));
                File.WriteAllText(original, "Windows replaced the original");
                Assert.IsTrue(controls.Apply(next));

                var reopened = new WallpaperControls(directory, () => current, path => current = path);
                Assert.IsTrue(reopened.GetStatus().canUndo);
                Assert.IsNotNull(reopened.GetStatus().lastChange);
                Assert.IsTrue(reopened.Undo());
                Assert.AreEqual("previous wallpaper", File.ReadAllText(current));
                Assert.IsFalse(reopened.GetStatus().canUndo);
                Assert.IsFalse(reopened.Undo());
                Assert.IsTrue(File.Exists(current));
            });
        }

        [TestMethod]
        public void FailedChangePreservesPreviousUndoAndPin()
        {
            WithStateDirectory(directory =>
            {
                string original = Path.Combine(directory, "before.jpg");
                string next = Path.Combine(directory, "next.jpg");
                string failing = Path.Combine(directory, "failing.jpg");
                File.WriteAllText(original, "previous wallpaper");
                File.WriteAllText(next, "current wallpaper");
                string current = original;
                var controls = new WallpaperControls(directory, () => current, path =>
                {
                    if (path == failing)
                        throw new InvalidOperationException("Native wallpaper update failed.");
                    current = path;
                });

                Assert.IsTrue(controls.Apply(next, pin: true));
                Assert.ThrowsException<InvalidOperationException>(() => controls.Apply(failing, pin: false));
                Assert.AreEqual(next, current);
                Assert.IsTrue(controls.GetStatus().pinned);
                Assert.IsTrue(controls.Undo());
                Assert.AreEqual("previous wallpaper", File.ReadAllText(current));
            });
        }

        private static void WithStateDirectory(Action<string> test)
        {
            string directory = Path.Combine(Path.GetTempPath(), "BingWallpaper2-Controls-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                test(directory);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
