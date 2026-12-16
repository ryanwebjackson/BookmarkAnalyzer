namespace BookmarkImportClient.Web.Models
{
    public class DiagnosticsViewModel
    {
        public string BookmarkStoreProvider { get; set; }

        public bool CanTestDatabase { get; set; }

        public bool? ConnectionSucceeded { get; set; }

        public string Message { get; set; }
    }
}
