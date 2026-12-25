using System.Text.RegularExpressions;

namespace KeyView.Core.Intelligence;

/// <summary>
/// Legal POPIA (Protection of Personal Information Act) de-identification filter.
/// Strips personal identifiers and secrets (emails, SA ID numbers, phone numbers, IP addresses,
/// file-system user paths, bearer/API tokens) before any metadata is written to separate raw AI/ML logs
/// or SFT/LoRA distillation datasets. Runs locally in microseconds — zero AI slowdown.
/// </summary>
public static partial class PopiaDeidentifier
{
    public const string GovernanceNote =
        "POPIA De-Identified | Policy 986 AED | License AED 900 | DPO Review Required Before External Export | Verify API Terms Before Distillation";

    public static string Deidentify(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var s = input;
        s = EmailRegex().Replace(s, "[EMAIL]");
        s = BearerTokenRegex().Replace(s, "[TOKEN]");
        s = KnownSecretRegex().Replace(s, "[SECRET]");
        s = WindowsUserPathRegex().Replace(s, @"C:\Users\[USER]\");
        s = UnixHomePathRegex().Replace(s, "/home/[USER]/");
        s = MacHomePathRegex().Replace(s, "/Users/[USER]/");
        s = Ipv4Regex().Replace(s, m => m.Value == "127.0.0.1" || m.Value == "0.0.0.0" ? m.Value : "[IP]");
        s = SaPhoneRegex().Replace(s, "[PHONE]");
        s = SaIdRegex().Replace(s, "[SA_ID]");
        return s;
    }

    public static bool ContainsPiiOrSecret(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return EmailRegex().IsMatch(text)
               || KnownSecretRegex().IsMatch(text)
               || SaIdRegex().IsMatch(text)
               || SaPhoneRegex().IsMatch(text);
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?i)\bBearer\s+[A-Za-z0-9_\-\.=]{12,}", RegexOptions.CultureInvariant)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"\b(?:sk-(?:proj|ant|svcacct|admin)-[A-Za-z0-9_\-]{8,}|sk_(?:live|test)_[A-Za-z0-9]{8,}|gh[pousr]_[A-Za-z0-9]{16,}|github_pat_[A-Za-z0-9_]{16,}|AIza[0-9A-Za-z_\-]{20,}|AKIA[0-9A-Z]{16}|cfut_[A-Za-z0-9_\-]{12,}|cfat_[A-Za-z0-9_\-]{12,}|xox[bpoa]-[A-Za-z0-9\-]{12,})", RegexOptions.CultureInvariant)]
    private static partial Regex KnownSecretRegex();

    [GeneratedRegex(@"[A-Za-z]:\\Users\\[^\\\/\s""']+\\", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WindowsUserPathRegex();

    [GeneratedRegex(@"/home/[^/\s""']+/", RegexOptions.CultureInvariant)]
    private static partial Regex UnixHomePathRegex();

    [GeneratedRegex(@"/Users/[^/\s""']+/", RegexOptions.CultureInvariant)]
    private static partial Regex MacHomePathRegex();

    [GeneratedRegex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Ipv4Regex();

    [GeneratedRegex(@"(?:\+27|0)\s?(?:6\d|7\d|8\d)[\s\-]?\d{3}[\s\-]?\d{4}\b", RegexOptions.CultureInvariant)]
    private static partial Regex SaPhoneRegex();

    // South African 13-digit ID number shape (YYMMDD SSSS C A Z)
    [GeneratedRegex(@"\b\d{6}\d{4}[01]\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex SaIdRegex();
}
