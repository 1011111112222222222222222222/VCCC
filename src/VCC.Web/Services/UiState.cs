using System.Globalization;

namespace VCC.Web.Services;

/// <summary>Language (vi/en) + formatting helpers.</summary>
public class UiState
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    public string Lang { get; private set; } = "vi";
    public bool IsEn => Lang == "en";
    public event Action? Changed;

    public void Toggle() { Lang = IsEn ? "vi" : "en"; Changed?.Invoke(); }
    public string T(string vi, string en) => IsEn ? en : vi;
    public static string Money(double v) => v.ToString("N0", Vi) + " ₫";
    public static string Date(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");
}
