using BookmarksManager;
using System;
using DataPersistence;
using System.Linq;

namespace BookmarkDataProcessor
{
    public static class Main
    {
        public static int LoadNetscapeStyleBookmarkFile(string path)
        {
            Console.WriteLine("Start DataProcessor Main");

            //TODO: If this is a temporary test harness,
            // either remove the class or the code below only.
            using var inputStream = new System.IO.FileStream(path, System.IO.FileMode.Open);
            var readerResult = new NetscapeBookmarkFileLoader().Load(inputStream);
            int recordsLoaded = readerResult.Count;
            BookmarkStore.SaveBookmarkItemsForUser(bookmarkItems: readerResult.Cast<IBookmarkItem>(), username: "ryjackson");

            Console.WriteLine("End DataProcessor Main.");

            return recordsLoaded;
        }
    }
}
