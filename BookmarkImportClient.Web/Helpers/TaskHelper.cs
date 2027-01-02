using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BookmarkImportClient.Web.Helpers;

public static class TaskHelper
{
    public static void TriggerBackgroundWork(Func<Task> work, ILogger logger)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Background task failed.");
            }
        });
    }

}
