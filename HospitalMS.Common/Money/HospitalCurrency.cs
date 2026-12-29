using System.Globalization;

namespace HospitalMS.Common.Money;

/// <summary>
/// The currencies a hospital can work in and how amounts are written. Amounts are stored with two decimals, so
/// currencies with three (such as KWD) are left out. Nothing here converts between currencies.
/// </summary>
public static class HospitalCurrency
{
    /// <summary>ISO 4217 codes and names, by code.</summary>
    public static readonly IReadOnlyDictionary<string, string> All = new SortedDictionary<string, string>(StringComparer.Ordinal)
    {
        ["AED"] = "UAE dirham", ["ARS"] = "Argentine peso", ["AUD"] = "Australian dollar", ["BDT"] = "Bangladeshi taka",
        ["BRL"] = "Brazilian real", ["BWP"] = "Botswana pula", ["CAD"] = "Canadian dollar", ["CHF"] = "Swiss franc",
        ["CLP"] = "Chilean peso", ["CNY"] = "Chinese yuan", ["COP"] = "Colombian peso", ["CZK"] = "Czech koruna",
        ["DKK"] = "Danish krone", ["EGP"] = "Egyptian pound", ["ETB"] = "Ethiopian birr", ["EUR"] = "Euro",
        ["FJD"] = "Fijian dollar", ["GBP"] = "Pound sterling", ["GHS"] = "Ghanaian cedi", ["HKD"] = "Hong Kong dollar",
        ["HUF"] = "Hungarian forint", ["IDR"] = "Indonesian rupiah", ["ILS"] = "Israeli shekel", ["INR"] = "Indian rupee",
        ["JMD"] = "Jamaican dollar", ["JPY"] = "Japanese yen", ["KES"] = "Kenyan shilling", ["KRW"] = "South Korean won",
        ["LKR"] = "Sri Lankan rupee", ["MAD"] = "Moroccan dirham", ["MWK"] = "Malawian kwacha", ["MXN"] = "Mexican peso",
        ["MYR"] = "Malaysian ringgit", ["MZN"] = "Mozambican metical", ["NAD"] = "Namibian dollar", ["NGN"] = "Nigerian naira",
        ["NOK"] = "Norwegian krone", ["NPR"] = "Nepalese rupee", ["NZD"] = "New Zealand dollar", ["PEN"] = "Peruvian sol",
        ["PHP"] = "Philippine peso", ["PKR"] = "Pakistani rupee", ["PLN"] = "Polish zloty", ["QAR"] = "Qatari riyal",
        ["RON"] = "Romanian leu", ["RWF"] = "Rwandan franc", ["SAR"] = "Saudi riyal", ["SEK"] = "Swedish krona",
        ["SGD"] = "Singapore dollar", ["THB"] = "Thai baht", ["TRY"] = "Turkish lira", ["TTD"] = "Trinidad and Tobago dollar",
        ["TZS"] = "Tanzanian shilling", ["UGX"] = "Ugandan shilling", ["USD"] = "US dollar", ["VND"] = "Vietnamese dong",
        ["XAF"] = "Central African CFA franc", ["XOF"] = "West African CFA franc", ["ZAR"] = "South African rand",
        ["ZMW"] = "Zambian kwacha", ["ZWG"] = "Zimbabwe Gold"
    };

    private static readonly HashSet<string> WithoutDecimals = ["CLP", "JPY", "KRW", "RWF", "UGX", "VND", "XAF", "XOF"];

    /// <summary>
    /// "USD 1,234.50", or "1,234.50" without a currency. The code and not a symbol, because "$" alone is the sign
    /// of many currencies. A fraction that was stored is always shown, also where the currency has none.
    /// </summary>
    public static string Format(decimal amount, string? currency)
    {
        var whole = currency is not null && WithoutDecimals.Contains(currency) && amount == decimal.Truncate(amount);
        var number = amount.ToString(whole ? "N0" : "N2", CultureInfo.InvariantCulture);
        return string.IsNullOrEmpty(currency) ? number : $"{currency}\u00a0{number}";
    }
}
