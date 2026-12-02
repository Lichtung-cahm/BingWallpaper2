using System;
using BingWallpaper.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTest
{
    [TestClass]
    public class CoreTest
    {
        [TestMethod]
        public void ArchiveUsesBingDatesAndSortsNewestFirst()
        {
            var archive = WallpaperManager.ParseArchive(@"{
                'images': [
                    {'startdate': '20261201', 'url': '/th?id=Older.jpg&pid=hp'},
                    {'startdate': '20261202', 'url': '/th?id=Latest.jpg&pid=hp', 'copyright': 'Image credit'}
                ]
            }");

            Assert.AreEqual(2, archive.Count);
            Assert.AreEqual(new DateTime(2026, 12, 2), archive[0].Date);
            Assert.AreEqual("Image credit", archive[0].Copyright);
            Assert.AreEqual("https://www.bing.com/th?id=Older.jpg&pid=hp", archive[1].Url.AbsoluteUri);
        }

        [TestMethod]
        public void ArchiveSkipsInvalidDatesAndNonBingUrls()
        {
            var archive = WallpaperManager.ParseArchive(@"{
                'images': [
                    {'startdate': '20260230', 'url': '/th?id=InvalidDate.jpg'},
                    {'startdate': '20261202', 'url': '//example.com/outside.jpg'},
                    {'startdate': '20261202', 'url': 'http://www.bing.com/th?id=Insecure.jpg'},
                    {'startdate': '20261202', 'url': {'unexpected': true}},
                    {'startdate': '20261201', 'url': '/th?id=Valid.jpg'},
                    null
                ]
            }");

            Assert.AreEqual(1, archive.Count);
            Assert.AreEqual(new DateTime(2026, 12, 1), archive[0].Date);
        }

        [TestMethod]
        public void CacheDistinguishesDateAndResolution()
        {
            var date = new DateTime(2026, 12, 2, 23, 58, 0);
            Assert.AreEqual("bing20261202_1920x1080.jpg", WallpaperManager.CacheFileName(date, (1920, 1080)));
            Assert.AreEqual("bing20261202_1920x1200.jpg", WallpaperManager.CacheFileName(date, (1920, 1200)));
            Assert.AreEqual("bing20261203_1920x1080.jpg", WallpaperManager.CacheFileName(date.AddMinutes(2), (1920, 1080)));
        }
    }
}
