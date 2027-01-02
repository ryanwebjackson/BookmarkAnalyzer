using System.Collections.Generic;

namespace BookmarkImportClient.Web.Models
{
    public class DiagnosticsViewModel
    {
        public List<string> BookmarkStoreProviders { get; set; }

        public bool CanTestDatabase { get; set; }

        public bool? ConnectionSucceeded { get; set; }

        //TODO: Consider making a List/Enumerable, or introducing a class/object here.
        public string Message { get; set; }
    }
}
