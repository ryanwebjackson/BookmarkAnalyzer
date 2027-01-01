using System.Collections.Generic;

namespace BookmarkImportClient.Web.Models
{
    public class DiagnosticsViewModel
    {
        public List<string> BookmarkStoreProviders { get; set; }

        public bool CanTestDatabase { get; set; }

        public bool? ConnectionSucceeded { get; set; }

        public string Message { get; set; }
    }
}
