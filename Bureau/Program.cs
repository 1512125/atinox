using System.Globalization;

namespace Atinox.Bureau;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        ApplicationConfiguration.Initialize();
        Interface.Demarrer();
        Application.Run(new FenetreConnexion());
    }
}
