namespace NewWorld.Api.Vin;
public sealed class VinDecoder(WmiCatalog catalog)
{
    public const string CurrentRules = "https://www.ecfr.gov/current/title-49/subtitle-B/chapter-V/part-565/subpart-B/section-565.15";
    public const string OlderYearCodes = "https://www.ecfr.gov/current/title-49/subtitle-B/chapter-V/part-565/subpart-C/section-565.25";
    public const string Notice = "Un VIN con estructura válida no certifica autenticidad física. Cotejá vehículo y documentación.";
    private const string YearCodes = "ABCDEFGHJKLMNPRSTVWXY123456789";
    private static readonly string[] Profiles = ["unspecified", "us", "us-light-1980-2039", "declared-not-required"];

    public VinOutcome Decode(VinInput input)
    {
        var errors = new Dictionary<string, string[]>();
        var trimmed = input.Vin?.Trim(' ', '\t', '\r', '\n') ?? "";
        var vinErrors = new List<string>();
        if (trimmed.Length != 17) vinErrors.Add("Ingresá un VIN de 17 caracteres.");
        if (trimmed.Any(c => !char.IsAsciiLetterOrDigit(c) || "IOQioq".Contains(c)))
            vinErrors.Add("Usá solo letras ASCII y números, sin I, O ni Q; no quites ni reemplaces caracteres internos.");
        if (vinErrors.Count > 0) errors["vin"] = vinErrors.ToArray();
        var profile = input.Profile?.Trim().ToLowerInvariant() ?? "unspecified";
        if (!Profiles.Contains(profile, StringComparer.Ordinal)) errors["profile"] = ["Elegí un perfil normativo disponible."];
        var basis = input.NonApplicabilityBasis?.Trim();
        if (basis?.Length > 300 || (profile == "declared-not-required" && string.IsNullOrWhiteSpace(basis)))
            errors["nonApplicabilityBasis"] = ["Indicá el fundamento documentado de no exigencia, hasta 300 caracteres."];
        if (errors.Count > 0) return new(null, errors);

        var vin = trimmed.ToUpperInvariant();
        var findings = new List<VinFinding>();
        var manufacturer = catalog.Lookup(vin);
        if (manufacturer.Status == "Unknown") findings.Add(new("WMI_NOT_IN_CATALOG", "Sin referencia en este catálogo pequeño. No equivale a un VIN inválido."));
        else findings.Add(new("WMI_REFERENCE_LIMIT", "Fabricante y país son los reportados en el registro WMI; no verifican ensamblaje ni identidad del vehículo.", manufacturer.SourceUrl));
        var us = profile is "us" or "us-light-1980-2039";
        var digit = new DigitReport(profile == "declared-not-required" ? "NotRequiredDeclared" : "UnknownApplicability", vin[8].ToString(), null, null,
            profile == "declared-not-required" ? basis : null);
        var year = new YearReport("NotEvaluated", vin[9].ToString(), null, [], "Sin contexto confirmado", []);
        if (!us)
        {
            findings.Add(new(profile == "declared-not-required" ? "NON_REQUIREMENT_DECLARED" : "CONTEXT_UNKNOWN",
                profile == "declared-not-required" ? "No exigencia declarada por el usuario; la aplicación no valida normativa externa a su perfil US."
                    : "No se infiere mercado por WMI. Año y dígito quedan sin evaluar."));
        }
        else
        {
            var expected = CheckDigit(vin).ToString();
            var matches = expected == vin[8].ToString();
            digit = new(matches ? "Matches" : "Mismatch", vin[8].ToString(), expected, CurrentRules, null);
            if (!matches) findings.Add(new("CHECK_DIGIT_MISMATCH", "El dígito no coincide bajo el perfil US declarado: revisá transcripción y aplicabilidad; no prueba adulteración.", CurrentRules));
            var index = YearCodes.IndexOf(vin[9]);
            if (index < 0)
            {
                year = new("UnknownCode", vin[9].ToString(), null, [], "1980–2039", [CurrentRules, OlderYearCodes]);
                findings.Add(new("YEAR_CODE_UNKNOWN", "Código de año sin correspondencia en la tabla del perfil seleccionado.", CurrentRules));
            }
            else if (profile == "us-light-1980-2039")
            {
                var resolved = (char.IsAsciiDigit(vin[6]) ? 1980 : 2010) + index;
                year = new("ResolvedForDeclaredContext", vin[9].ToString(), resolved, [resolved], "1980–2039 confirmado por el usuario", [CurrentRules, OlderYearCodes]);
            }
            else
            {
                year = new("AmbiguousWithinReferenceWindow", vin[9].ToString(), null, [1980 + index, 2010 + index], "1980–2039; no confirma pertenencia del vehículo al intervalo", [CurrentRules, OlderYearCodes]);
                findings.Add(new("YEAR_CYCLE_AMBIGUOUS", "Hay más de un candidato en la ventana de referencia; no se elige el más reciente.", CurrentRules));
            }
            var digits = profile == "us-light-1980-2039" ? 5 : 4;
            if (vin[^digits..].Any(c => !char.IsAsciiDigit(c)))
                findings.Add(new("US_NUMERIC_SUFFIX_REQUIRED", $"El perfil declarado exige los últimos {digits} caracteres numéricos; requiere cotejo.", CurrentRules));
        }
        return new(new(vin, vin != input.Vin, profile, true, manufacturer, year, digit, findings.ToArray(), Notice), errors);
    }
    private static char CheckDigit(string vin)
    {
        const string letters = "ABCDEFGHJKLMNPRSTUVWXYZ";
        int[] values = [1,2,3,4,5,6,7,8,1,2,3,4,5,7,9,2,3,4,5,6,7,8,9];
        int[] weights = [8,7,6,5,4,3,2,10,0,9,8,7,6,5,4,3,2];
        var sum = 0;
        for (var i = 0; i < vin.Length; i++) sum += (char.IsAsciiDigit(vin[i]) ? vin[i] - '0' : values[letters.IndexOf(vin[i])]) * weights[i];
        var remainder = sum % 11;
        return remainder == 10 ? 'X' : (char)('0' + remainder);
    }
}
