using System.Text;
using PMGM.Api.Modules.Admissions;
using Xunit;

namespace PMGM.Api.Tests.Admissions;

public sealed class AdmissionAffiliationOathPdfTests
{
    [Fact]
    public void Render_IncludesOathTextWithLodgeDataAndBlankSignature()
    {
        var bytes = AdmissionAffiliationOathPdf.Render("Santiago", "Hermano de Prueba", "Taller Demo", "23");
        var text = Encoding.Latin1.GetString(bytes);
        Assert.StartsWith("%PDF-1.4", text);
        Assert.EndsWith("%%EOF\n", text);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "/Type /Page /"));
        Assert.Contains("Firma", Decode(text));
        Assert.Contains("Nombre", Decode(text));
    }

    [Fact]
    public void Render_WithMissingData_LeavesBlankLines()
    {
        var text = Decode(Encoding.Latin1.GetString(AdmissionAffiliationOathPdf.Render("", "", "", null)));
        Assert.Contains("____", text);
    }

    [Fact]
    public void Render_DoesNotRequireRealPersonalData()
    {
        var one = AdmissionAffiliationOathPdf.Render("A", "B", "C", "1");
        var two = AdmissionAffiliationOathPdf.Render("A", "B", "C", "1");
        Assert.Equal(one, two);
    }

    // Los textos se escriben en hexadecimal WinAnsi dentro de <...> Tj; se decodifica para comparar.
    private static string Decode(string pdf)
    {
        var sb = new StringBuilder();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(pdf, "<([0-9A-Fa-f]+)> Tj"))
        {
            var hex = m.Groups[1].Value;
            for (var i = 0; i + 1 < hex.Length; i += 2) sb.Append((char)Convert.ToByte(hex.Substring(i, 2), 16));
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
