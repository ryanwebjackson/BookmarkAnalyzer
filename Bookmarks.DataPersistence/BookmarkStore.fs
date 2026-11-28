namespace DataPersistence

    open System.Collections.Generic
    open BookmarksManager // Third-party helper library
    // FSharp.Configuration - Wouldn't load with the correct .NET version - now .NET Core 2.2.
    open System.Configuration

    module BookmarkStore =

        // Intention - Use the below lines to persist bookmark data to Azure,
        // or another data store (as opposed to in memory only).
        let appSettings = System.Configuration.ConfigurationManager.ConnectionStrings
        let connStrSettings = appSettings.Item("AzureBookmarkStore")

        let private _bookmarkItems = new List<KeyValuePair<string, IBookmarkItem>>()
        // ^Consider using Concurrent classes for the above.

        let saveBookmarkItem(bookmarkItem:IBookmarkItem, username:string) =
            _bookmarkItems.Add(new KeyValuePair<string, IBookmarkItem>(username, bookmarkItem))

        let SaveBookmarkItemsForUser(bookmarkItems:seq<IBookmarkItem>, username:string) =
            bookmarkItems |> Seq.iter (fun item -> saveBookmarkItem(item, username))

        let GetBookmarkItemsForUser(username:string) : seq<IBookmarkItem> =
            _bookmarkItems
            |> Seq.filter (fun item -> item.Key = username)
            |> Seq.map (fun (result:KeyValuePair<string, IBookmarkItem>) -> result.Value)
