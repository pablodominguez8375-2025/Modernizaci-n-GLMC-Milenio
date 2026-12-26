using System.Globalization;
using System.Text;
using PMGM.Api.Modules.FormConfiguration;

namespace PMGM.Api.Modules.Admissions;

/// <summary>
/// Juramento de afiliación 2026 (afiliación e incorporación) en PDF carta, sin dependencias. Se arma al momento de pedirlo con los datos
/// del expediente aprobado (Hermano, Taller, número y Oriente); la fecha del juramento y la firma quedan en blanco para el acto. No se guarda.
/// </summary>
public static class AdmissionAffiliationOathPdf
{
    private const double W = 612, H = 792, Left = 85, Right = 527;

    public static byte[] Render(string oriente, string fullName, string lodgeName, string? lodgeNumber)
    {
        var page = new StringBuilder();
        string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        void Text(double x, double y, string s, bool bold, int size) =>
            page.Append("0.090 0.120 0.180 rg\nBT /").Append(bold ? "F2" : "F1").Append(' ').Append(size).Append(" Tf 1 0 0 1 ")
                .Append(F(x)).Append(' ').Append(F(y)).Append(" Tm <")
                .Append(CandidateFormCapturePdf.HexWinAnsi(CandidateFormCapturePdf.Printable(s))).Append("> Tj ET\n");
        void Rule(double y) => page.Append("0 G 0.6 w ").Append(F(Left)).Append(' ').Append(F(y)).Append(" m ").Append(F(Left + 280)).Append(' ').Append(F(y)).Append(" l S\n");

        var number = string.IsNullOrWhiteSpace(lodgeNumber) ? "____" : lodgeNumber.Trim();
        var y = H - 110;
        Text(Left, y, "Juramento de afiliación", true, 18); y -= 40;
        Text(Left, y, $"Oriente de {OrBlank(oriente, 28)}, a ___ de _____________ de 20__ e.v.", false, 11); y -= 36;

        var body = $"Yo, {OrBlank(fullName, 40)}, en presencia del G.A.D.U. y de esta R.L. regularmente constituida, juro, bajo mi fe masónica, " +
                   "obedecer sin restricciones la Constitución y los Estatutos Generales de la Gran Logia Mixta de Chile, así como el reglamento " +
                   $"particular de la R.L. {OrBlank(lodgeName, 40)} n.° {number}, a la cual debo obediencia y lealtad.";
        foreach (var line in Wrap(body, 78)) { Text(Left, y, line, false, 11); y -= 17; }

        y -= 70;
        Rule(y + 14); Text(Left, y, "Nombre", false, 10);
        Text(Left, y + 18, CandidateFormCapturePdf.Printable(fullName), false, 11);
        y -= 70;
        Rule(y + 14); Text(Left, y, "Firma", false, 10);
        return Build(page.ToString());
    }

    private static string OrBlank(string? value, int blankLength)
        => string.IsNullOrWhiteSpace(value) ? new string('_', blankLength) : value.Trim();

    private static List<string> Wrap(string input, int maxChars)
    {
        var result = new List<string>(); var cur = new StringBuilder();
        foreach (var word in CandidateFormCapturePdf.Printable(input).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (cur.Length > 0 && cur.Length + 1 + word.Length > maxChars) { result.Add(cur.ToString()); cur.Clear(); }
            if (cur.Length > 0) cur.Append(' ');
            cur.Append(word);
        }
        if (cur.Length > 0) result.Add(cur.ToString());
        return result;
    }

    private static byte[] Build(string content)
    {
        string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var stream = Encoding.ASCII.GetBytes(content);
        var objects = new List<byte[]>
        {
            Array.Empty<byte>(),
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Count 1 /Kids [5 0 R] >>"),
            Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
            Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"),
            Encoding.ASCII.GetBytes($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(W)} {F(H)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents 6 0 R >>"),
            Encoding.ASCII.GetBytes($"<< /Length {stream.Length} >>\nstream\n" + content + "\nendstream")
        };
        using var file = new MemoryStream();
        void Ascii(string s) => file.Write(Encoding.ASCII.GetBytes(s));
        Ascii("%PDF-1.4\n");
        var offsets = new long[objects.Count];
        for (var id = 1; id < objects.Count; id++) { offsets[id] = file.Position; Ascii($"{id} 0 obj\n"); file.Write(objects[id]); Ascii("\nendobj\n"); }
        var xref = file.Position;
        Ascii($"xref\n0 {objects.Count}\n0000000000 65535 f \n");
        for (var id = 1; id < objects.Count; id++) Ascii($"{offsets[id]:D10} 00000 n \n");
        Ascii($"trailer\n<< /Size {objects.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return file.ToArray();
    }
}
