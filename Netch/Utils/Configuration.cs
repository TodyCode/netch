using Netch.Enums;
using Netch.Forms;

namespace Netch.Utils;

public static class Configuration
{
    public static string DataDirectoryFullName => Path.Combine(Global.NetchDir, "data");
    public static string FileFullName => Store.FilePath;
    private static readonly ConfigurationStore Store = new(DataDirectoryFullName);

    public static async Task LoadAsync()
    {
        Global.Settings = await Store.LoadAsync();
    }

    [Fody.ConfigureAwait(true)]
    public static async Task<bool> SaveAsync()
    {
        try
        {
            await Store.SaveAsync(Global.Settings);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Save Configuration error: {FileName}", FileFullName);
            MessageBoxX.Show(i18N.Translate("Configuration save failed. Changes are still in memory. Check the log and retry.") +
                "\n" + FileFullName, LogLevel.ERROR);
            return false;
        }
    }
}
