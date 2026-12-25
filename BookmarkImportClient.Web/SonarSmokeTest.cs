using System;

namespace BookmarkImportClient.Web
{
    public class SonarSmokeTest
    {
        // TODO: remove this file after testing Sonar
        private string password = "hunter2";

        public void DoNothing()
        {
            try
            {
                throw new InvalidOperationException("test");
            }
            catch (Exception)
            {
                // empty catch, swallowed exception
            }

            int unused = 42;
        }
    }
}
