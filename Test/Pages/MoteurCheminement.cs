namespace Test.Pages;

// Modèle géométrique de pré-dimensionnement. Longueurs en mm, surfaces en mm².
public static class MoteurCheminement
{
    public record Ligne(string Type, string Reference, string Famille, double Diametre, int Quantite);
    public record Point(double X, double Y, double Rayon, string Type, string Reference, string Famille);
    public record Solution(double Largeur, double Hauteur, double Utile, double Aire,
        double Besoin, int Couches, double DebutEcart, double Ecart, IReadOnlyList<Point> Positions)
    {
        public double Libre => 100 * (1 - Aire / Utile);
    }

    private static readonly int[] Largeurs = [50,100,150,200,300,400,500,600];
    private static readonly int[] Interieurs = [30,37,47,56,67,82,120];
    private const double Hauteur = 54;
    private const double Epsilon = 1e-8;

    public record Variante(int Dimension, double Utile, double Aire, double Besoin, Solution? Coupe)
    {
        public string Motif => Utile <= 0 ? "Écart trop large" :
            Utile + Epsilon < Aire ? "Capacité insuffisante" :
            Utile + Epsilon < Besoin ? "Réserve insuffisante" :
            Coupe is null ? "Placement non trouvé" : "Placement complet";
    }

    public static Solution? Calculer(IReadOnlyList<Ligne> lignes, bool fourreau,
        double pourcentage, bool reserveLibre, double ecart, int limite) =>
        Comparer(lignes, fourreau, pourcentage, reserveLibre, ecart, limite)
            .FirstOrDefault(v => v.Coupe != null)?.Coupe;

    public static IEnumerable<Variante> Comparer(IReadOnlyList<Ligne> lignes, bool fourreau,
        double pourcentage, bool reserveLibre, double ecart, int limite)
    {
        if (lignes.Count == 0 || lignes.Any(l => l.Quantite is < 1 or > 999 ||
            !double.IsFinite(l.Diametre) || l.Diametre <= 0 ||
            string.IsNullOrWhiteSpace(l.Reference) || string.IsNullOrWhiteSpace(l.Type)) ||
            !double.IsFinite(pourcentage) || pourcentage < 0 || pourcentage > 100 ||
            (reserveLibre && pourcentage >= 100) || !double.IsFinite(ecart) || ecart < 0 ||
            limite is < 1 or > 9) yield break;

        var liste = lignes.OrderBy(l => l.Famille, StringComparer.Ordinal)
            .ThenByDescending(l => l.Diametre).ThenBy(l => l.Type, StringComparer.Ordinal)
            .ThenBy(l => l.Reference, StringComparer.Ordinal).ThenByDescending(l => l.Quantite).ToArray();
        bool mixte = liste.First().Famille != liste.Last().Famille;
        if (fourreau && mixte) yield break;
        if (!mixte) ecart = 0;
        double aire = liste.Sum(l => Math.PI / 4 * l.Diametre * l.Diametre * l.Quantite);
        double besoin = reserveLibre ? aire / (1 - pourcentage / 100) : aire * (1 + pourcentage / 100);
        foreach (int largeur in fourreau ? Interieurs : Largeurs)
        {
            // Coefficients hérités du projet, aucune valeur normative présumée.
            double utile = fourreau ? Math.PI * largeur * largeur / 4 * 0.333
                                     : (largeur - ecart) * Hauteur * 0.60;
            if (utile + Epsilon < besoin || utile <= 0)
            {
                yield return new(largeur, Math.Max(0, utile), aire, besoin, null);
                continue;
            }
            if (fourreau)
            {
                var places = EnFourreau(liste, largeur);
                yield return new(largeur, utile, aire, besoin, places == null ? null :
                    new Solution(largeur, largeur, utile, aire, besoin, 0, 0, 0, places));
                continue;
            }
            // Priorité à la plus petite largeur puis au moins de couches possible.
            Solution? coupe = null;
            for (int max = 1; max <= limite; max++)
            {
                var places = new List<Point>();
                double x = 0, debut = 0;
                int couches = 0;
                bool complet = true;
                string famille = liste[0].Famille;
                foreach (var l in liste)
                {
                    if (famille != l.Famille) { debut = x; x += ecart; famille = l.Famille; }
                    double d = l.Diametre;
                    int hauteurPile = Math.Min(max, (int)Math.Floor((Hauteur + Epsilon) / d));
                    if (hauteurPile < 1) { complet = false; break; }
                    int colonnes = (l.Quantite + hauteurPile - 1) / hauteurPile;
                    if (x + colonnes * d > largeur + Epsilon) { complet = false; break; }
                    // Ne jamais empiler deux lignes distinctes.
                    for (int i = 0; i < l.Quantite; i++)
                    {
                        int rang = i / colonnes;
                        places.Add(new(x + (i % colonnes + .5) * d, Hauteur - (rang + .5) * d, d / 2, l.Type, l.Reference, l.Famille));
                        couches = Math.Max(couches, rang + 1);
                    }
                    x += colonnes * d;
                }
                if (!complet) continue;
                coupe = new(largeur, Hauteur, utile, aire, besoin, couches, debut, ecart, places);
                break;
            }
            yield return new(largeur, utile, aire, besoin, coupe);
        }
    }

    // Rangées horizontales disjointes. La corde est calculée au rayon réduit R-r.
    // Deux décalages sont essayés. Une absence de solution ne prouve pas l'impossibilité.
    private static List<Point>? EnFourreau(Ligne[] lignes, double diametre)
    {
        double R = diametre / 2;
        foreach (double marge in new[] {0d, lignes[0].Diametre / 2})
        {
            var places = new List<Point>();
            double y = marge, x = 0, hauteur = 0;
            bool complet = true;
            foreach (var l in lignes)
            {
                double d = l.Diametre, r = d / 2;
                for (int i = 0; i < l.Quantite; i++)
                {
                    bool pose = false;
                    while (y + d <= diametre + Epsilon)
                    {
                        double dy = y + r - R;
                        double corde = Math.Sqrt(Math.Max(0, (R-r)*(R-r) - dy*dy));
                        double centre = Math.Max(x + r, R - corde);
                        if (centre <= R + corde + Epsilon)
                        {
                            places.Add(new(centre, y+r, r, l.Type, l.Reference, l.Famille));
                            x = centre+r;
                            hauteur = Math.Max(hauteur, d);
                            pose = true;
                            break;
                        }
                        if (hauteur <= 0) break;
                        y += hauteur;
                        hauteur = x = 0;
                    }
                    if (!pose) { complet = false; break; }
                }
                if (!complet) break;
            }
            if (complet) return places;
        }
        return null;
    }
}
