using System.Text.Json;
namespace Test.Pages;

public record CablePerso(string Type, string Designation, double DiameterMm)
{
    public static string Encoder(List<CablePerso> items) => JsonSerializer.Serialize(items, CatalogueJson.Default.ListCablePerso);
    public static string Key(string t,string d) => Diametres.Nom(t).ToUpperInvariant()+"|"+d.Trim().ToUpperInvariant().Replace(" ","").Replace("×","X").Replace(".",",");
    public static List<CablePerso> Decoder(string json, List<Home.CableType> origine, List<CablePerso> existants)
    {
        var ajouts=JsonSerializer.Deserialize(json,CatalogueJson.Default.ListCablePerso) ?? throw new InvalidDataException("Liste absente.");
        var ids=origine.SelectMany(t=>(t.References ?? []).Select(r=>Key(t.Type,r.Designation))).Concat(existants.Select(x=>Key(x.Type,x.Designation))).ToHashSet();
        List<CablePerso> resultat=[..existants];
        foreach(var x in ajouts)
        {
            if(x==null || string.IsNullOrWhiteSpace(x.Type) || string.IsNullOrWhiteSpace(x.Designation) || x.Type.Length>100 || x.Designation.Length>100 ||
                !double.IsFinite(x.DiameterMm) || x.DiameterMm is < 0.1 or > 500)
                throw new InvalidDataException("Type et référence obligatoires, diamètre entre 0,1 et 500 mm.");
            var t=origine.Select(f=>f.Type).Concat(resultat.Select(f=>f.Type)).FirstOrDefault(f=>string.Equals(Diametres.Nom(f),Diametres.Nom(x.Type),StringComparison.OrdinalIgnoreCase)) ?? Diametres.Nom(x.Type);
            if(!ids.Add(Key(t,x.Designation))) throw new InvalidDataException($"Doublon : {t} {x.Designation}. Donne une référence distincte à ta variante.");
            resultat.Add(new(t,x.Designation.Trim(),x.DiameterMm));
        }
        if(Encoder(resultat).Length>500000) throw new InvalidDataException("Bibliothèque trop volumineuse.");
        return resultat;
    }
}
[System.Text.Json.Serialization.JsonSerializable(typeof(List<CablePerso>))]
internal partial class CatalogueJson : System.Text.Json.Serialization.JsonSerializerContext { }
