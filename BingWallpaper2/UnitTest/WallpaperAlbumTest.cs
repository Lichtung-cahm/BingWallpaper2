using System;
using System.Linq;
using BingWallpaper.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTest
{
    [TestClass]
    public class WallpaperAlbumTest
    {
        [TestMethod]
        public void ParsesArchivedImagesAndRejectsUnexpectedSources()
        {
            var photos = WallpaperAlbum.ParseHistory(@"[
                {'date':'2026-11-05','title':'晚霞','copyright':'Image credit',
                 'bing_url':'https://bing.com/th?id=OHR.Sunset_ZH-CN123_UHD.jpg'},
                {'date':'2026-11-06','bing_url':'https://www.bing.com/th?id=OHR.Hills_ZH-CN456_1920x1080.jpg&pid=hp'},
                {'date':'2026-11-07','bing_url':'https://example.com/th?id=OHR.Hills_UHD.jpg'},
                {'date':'2026-11-08','bing_url':'https://www.bing.com:8080/th?id=OHR.Hills_UHD.jpg'},
                {'date':'2026-11-09','bing_url':'https://www.bing.com/search?id=OHR.Hills_UHD.jpg'},
                {'date':'2026-11-31','bing_url':'https://www.bing.com/th?id=OHR.Hills_UHD.jpg'},
                {'date':'2026-11-11','bing_url':null}
            ]");

            Assert.AreEqual(2, photos.Count);
            Assert.AreEqual(new DateTime(2026, 11, 5), photos[0].Date);
            Assert.AreEqual("晚霞", photos[0].Title);
            Assert.AreEqual("Image credit", photos[0].Credit);
            Assert.AreEqual("OHR.Sunset_ZH-CN123", photos[0].ImageKey);
            Assert.AreEqual("OHR.Hills_ZH-CN456", photos[1].ImageKey);
        }

        [TestMethod]
        public void MergesThirtyDatesAcrossAMonthBoundaryWithBingFirst()
        {
            var today = new DateTime(2026, 12, 2);
            var history = Enumerable.Range(-1, 33)
                .Select(offset => new WallpaperAlbum.Photo(today.AddDays(-offset), "archive", null, null));
            var bing = new WallpaperAlbum.Photo(today.AddDays(-1), "official", null, null);

            var photos = WallpaperAlbum.MergeRecent(new[] { bing }, history, today);

            Assert.AreEqual(30, photos.Count);
            Assert.AreEqual(today, photos[0].Date);
            Assert.AreEqual(today.AddDays(-29), photos.Last().Date);
            Assert.AreSame(bing, photos[1]);
        }

        [TestMethod]
        public void UsesYesterdayIfTodaysImageHasNotAppeared()
        {
            var today = new DateTime(2026, 12, 2);
            var history = Enumerable.Range(1, 31)
                .Select(offset => new WallpaperAlbum.Photo(today.AddDays(-offset), "archive", null, null));

            var photos = WallpaperAlbum.MergeRecent(Array.Empty<WallpaperAlbum.Photo>(), history, today);

            Assert.AreEqual(30, photos.Count);
            Assert.AreEqual(today.AddDays(-1), photos[0].Date);
            Assert.AreEqual(today.AddDays(-30), photos.Last().Date);
        }
    }
}
