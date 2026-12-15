using System;
using System.IO;
using BookmarksManager;

namespace BookmarkDataProcessor
{
    public sealed class NetscapeBookmarkFileLoader
    {
        public BookmarkFolder Load(Stream input)
        {
            ArgumentNullException.ThrowIfNull(input);
            return new NetscapeBookmarksReader().Read(input);
        }
    }
}
