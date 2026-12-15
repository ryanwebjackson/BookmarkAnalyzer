using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using BookmarksManager;

namespace DataPersistence
{
    public static class BookmarkStore
    {
        // Intention - Use the below lines to persist bookmark data to Azure,
        // or another data store (as opposed to in memory only).
        public static readonly ConnectionStringSettingsCollection AppSettings =
            ConfigurationManager.ConnectionStrings;

        public static readonly ConnectionStringSettings ConnStrSettings =
            AppSettings["AzureBookmarkStore"];

        private static readonly List<KeyValuePair<string, IBookmarkItem>> _bookmarkItems = new();
        // ^Consider using Concurrent classes for the above.

        public static void SaveBookmarkItem(IBookmarkItem bookmarkItem, string username)
        {
            _bookmarkItems.Add(new KeyValuePair<string, IBookmarkItem>(username, bookmarkItem));
        }

        public static void SaveBookmarkItemsForUser(IEnumerable<IBookmarkItem> bookmarkItems, string username)
        {
            foreach (var item in bookmarkItems)
            {
                SaveBookmarkItem(item, username);
            }
        }

        public static IEnumerable<IBookmarkItem> GetBookmarkItemsForUser(string username)
        {
            return _bookmarkItems
                .Where(item => item.Key == username)
                .Select(result => result.Value);
        }
    }
}
