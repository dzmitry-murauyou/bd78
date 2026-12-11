using DormitoryDbManager.Forms;
using DormitoryDbManager.Models;

namespace DormitoryDbManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        Application.ThreadException += (_, args) =>
        {
            MessageBox.Show(
                args.Exception.Message,
                "PostgreSQL Studio — Ошибка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };

        var settings = ConnectionSettings.Load();
        Application.Run(new MainForm(settings));
    }
}
