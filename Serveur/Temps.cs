using System.Globalization;

namespace Atinox.Serveur;

internal static class Temps
{
    private static readonly TimeZoneInfo Fuseau = TimeZoneInfo.Local;

    public static DateTimeOffset Local(long unix) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(unix), Fuseau);

    public static long Maintenant() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static long A(DateOnly jour, TimeOnly heure) =>
        Convertir(jour.ToDateTime(heure)).ToUnixTimeSeconds();

    public static long Lire(string? valeur)
    {
        if (!DateTime.TryParseExact(valeur, ["yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            Fuseau.IsInvalidTime(date) || Fuseau.IsAmbiguousTime(date))
            throw new RequeteInvalide("Choisis une date et une heure valides sur l’horloge du serveur.");
        return Convertir(date).ToUnixTimeSeconds();
    }

    public static TimeOnly HeurePause(string? valeur) =>
        TimeOnly.TryParseExact(valeur, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var heure)
            ? heure
            : throw new RequeteInvalide("Indique l’heure de la pause au format HH:mm.");

    public static (long Debut, long Fin) Pause(DateOnly jour, string debut, int minutes)
    {
        var heure = HeurePause(debut);
        return (A(jour, heure), A(jour, heure.AddMinutes(minutes)));
    }

    public static int Intersection(long debut, long fin, long autreDebut, long autreFin) =>
        (int)Math.Max(0, Math.Min(fin, autreFin) - Math.Max(debut, autreDebut));

    private static DateTimeOffset Convertir(DateTime locale)
    {
        // Une pause peut être configurée pendant l’heure sautée lors d’un changement d’heure.
        while (Fuseau.IsInvalidTime(locale))
            locale = locale.AddMinutes(1);
        return new DateTimeOffset(locale, Fuseau.GetUtcOffset(locale));
    }
}

internal sealed class RequeteInvalide(string message, int statut = 400) : Exception(message)
{
    public int Statut { get; } = statut;
}
