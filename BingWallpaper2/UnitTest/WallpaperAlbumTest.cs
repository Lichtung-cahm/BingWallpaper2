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

            // 日期无效的条目丢弃；Bing 链接不可信的条目保留，但只用存档图片。
            Assert.AreEqual(6, photos.Count);
            Assert.AreEqual(new DateTime(2026, 11, 5), photos[0].Date);
            Assert.AreEqual("晚霞", photos[0].Title);
            Assert.AreEqual("Image credit", photos[0].Credit);
            Assert.AreEqual("OHR.Sunset_ZH-CN123", photos[0].ImageKey);
            Assert.AreEqual("OHR.Hills_ZH-CN456", photos[1].ImageKey);
            Assert.IsTrue(photos.Skip(2).All(photo => photo.ImageKey == null));
            Assert.AreEqual("https://bing.npanuhin.me/CN/zh/2026-11-07.jpg", photos[2].ArchiveImage.AbsoluteUri);
        }

        [TestMethod]
        public void OldOrPlaceholderBingLinksFallBackToTheArchiveImage()
        {
            var photos = WallpaperAlbum.ParseHistory(@"[
                {'date':'2015-03-01','bing_url':'https://www.bing.com/th?id=OHR.Placeholder_ZH-CN1_UHD.jpg'},
                {'date':'2015-03-02','bing_url':'https://www.bing.com/th?id=OHR.Placeholder_ZH-CN1_UHD.jpg'}
            ]");

            Assert.AreEqual(2, photos.Count);
            Assert.IsTrue(photos.All(photo => photo.ImageKey == null));
            CollectionAssert.AreEqual(new[] { new Uri("https://bing.npanuhin.me/CN/zh/2015-03-01.jpg") },
                WallpaperAlbum.GetFullImageSources(photos[0]).ToArray());

            var today = new DateTime(2026, 12, 21);
            var old = new WallpaperAlbum.Photo(new DateTime(2020, 5, 1), "OHR.Old_ZH-CN1", null, null);
            var recent = new WallpaperAlbum.Photo(new DateTime(2026, 12, 1), "OHR.New_ZH-CN1", null, null);
            Assert.IsFalse(WallpaperAlbum.UsesBingImage(old, today));
            Assert.IsTrue(WallpaperAlbum.UsesBingImage(recent, today));
        }

        [TestMethod]
        public void DateViewListsThePickedDayAndTheDaysBefore()
        {
            var picked = new DateTime(2018, 3, 1);
            var history = Enumerable.Range(-3, 12)
                .Select(offset => new WallpaperAlbum.Photo(picked.AddDays(-offset), null, null, null))
                .Where(photo => photo.Date != picked.AddDays(-2));

            var photos = WallpaperAlbum.MergeRange(history, picked, WallpaperAlbum.DateViewDays);

            Assert.AreEqual(6, photos.Count);
            Assert.AreEqual(picked, photos[0].Date);
            Assert.AreEqual(picked.AddDays(-6), photos.Last().Date);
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

        [TestMethod]
        public void HistoricalWallpaperUsesTheSelectedImageAndAnIndependentCacheFile()
        {
            var date = new DateTime(2026, 11, 3);
            var selected = new WallpaperAlbum.Photo(date, "OHR.Selected_ZH-CN123", null, null);
            var other = new WallpaperAlbum.Photo(date, "OHR.Other_ZH-CN456", null, null);
            var dimensions = (1920, 1080);

            Assert.AreEqual("https://www.bing.com/th?id=OHR.Selected_ZH-CN123_1920x1080.jpg",
                WallpaperAlbum.GetImageUri(selected, thumbnail: false).AbsoluteUri);
            var name = WallpaperManager.AlbumCacheFileName(selected, dimensions);
            StringAssert.StartsWith(name, "bing20261103_1920x1080_");
            Assert.AreNotEqual(name, WallpaperManager.CacheFileName(date, dimensions));
            Assert.AreNotEqual(name, WallpaperManager.AlbumCacheFileName(other, dimensions));
            Assert.AreNotEqual(name, WallpaperManager.AlbumCacheFileName(selected, (1366, 768)));
        }

        [TestMethod]
        public void SavingUsesTheOriginalImageAndAReadableFileName()
        {
            var date = new DateTime(2026, 11, 5);
            var titled = new WallpaperAlbum.Photo(date, "OHR.Sunset_ZH-CN123", "晚霞/海边: \"黄昏\"?", null);
            var untitled = new WallpaperAlbum.Photo(date, "OHR.Hills_ZH-CN456", "  ", null);

            Assert.AreEqual("https://www.bing.com/th?id=OHR.Sunset_ZH-CN123_UHD.jpg",
                WallpaperAlbum.GetOriginalImageUri(titled).AbsoluteUri);
            Assert.AreEqual("必应壁纸_2026-11-05_晚霞海边 黄昏.jpg", WallpaperAlbum.GetSuggestedFileName(titled));
            Assert.AreEqual("必应壁纸_2026-11-05.jpg", WallpaperAlbum.GetSuggestedFileName(untitled));
        }
    }
}
