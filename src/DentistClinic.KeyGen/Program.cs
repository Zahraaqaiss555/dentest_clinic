using DentistClinic.KeyGen.Forms;

namespace DentistClinic.KeyGen;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainKeyGenForm());
    }
}
