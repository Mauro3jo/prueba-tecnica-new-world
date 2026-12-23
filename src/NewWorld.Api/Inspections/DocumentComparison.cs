using NewWorld.Api.Vin;
namespace NewWorld.Api.Inspections;
public static class DocumentComparison
{
    public static VinReport AddYearFinding(VinReport report, int? documentYear)
    {
        if (!documentYear.HasValue) return report;
        var finding = report.ModelYear.Year.HasValue && documentYear != report.ModelYear.Year
            ? new VinFinding("DOCUMENT_YEAR_DIFFERENCE", $"Año documental declarado {documentYear} frente a año condicional {report.ModelYear.Year}; requiere cotejo, no prueba adulteración.")
            : report.ModelYear.Year is null ? new VinFinding("DOCUMENT_YEAR_NOT_COMPARED", "No se compara el año documental porque el año VIN no está resuelto en el contexto declarado.") : null;
        return finding is null ? report : report with { Findings = [.. report.Findings, finding] };
    }
}
