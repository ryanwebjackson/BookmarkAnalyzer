using System;
using System.Threading.Tasks;

namespace BookmarkImportClient.Web.Helpers;

public static class TaskHelper
{
    public static void TriggerBackgroundWork(Func<Task> work)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception ex)
            {
                System.Console.Error.WriteLine($"Background task failed: {ex}");
            }
        });
    }

}
