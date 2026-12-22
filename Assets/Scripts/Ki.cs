using System;
using UnityEngine;

/// <summary>
/// The player's inner strength, counted in years of training. It is never spent, and it sets how hard every strike hits.
/// </summary>
public class Ki : MonoBehaviour
{
    [Tooltip("Ki the player starts with (years).")]
    [SerializeField] float years;
    [Tooltip("Strikes hit this many times harder at 1 year of ki than with none.")]
    [SerializeField] float powerAtOneYear = 10f / 3f;
    [Tooltip("From 1 year on, every tenfold increase in ki multiplies power by this.")]
    [SerializeField] float powerPerTenfold = 2f;

    /// <summary>Raised after the amount of ki changes.</summary>
    public event Action Changed;

    public float Years => years;

    /// <summary>What the base damage of a strike is multiplied by.</summary>
    public float Power => years < 1f
        ? Mathf.Lerp(1f, powerAtOneYear, Mathf.Sqrt(Mathf.Max(0f, years)))
        : powerAtOneYear * Mathf.Pow(powerPerTenfold, Mathf.Log10(years));

    /// <summary>How often the power has doubled since the start. Used to scale the size of impacts.</summary>
    public float Doublings => Mathf.Log(Power, 2f);

    public void Add(float amount) => Set(years + amount);

    public void Set(float amount)
    {
        years = Mathf.Max(0f, amount);
        Changed?.Invoke();
    }

    /// <summary>An amount of ki in words, such as "3 weeks", "4 months" or "12 years".</summary>
    public static string Describe(float years)
    {
        if (years <= 0f) return "None";
        if (years < 1f / 12f) return Count(years * 52f, "week");
        if (years < 1f) return Count(years * 12f, "month");
        return Count(years, "year");
    }

    static string Count(float amount, string unit)
    {
        int whole = Mathf.Max(1, Mathf.FloorToInt(amount + 0.01f));
        return whole == 1 ? $"1 {unit}" : $"{whole:N0} {unit}s";
    }
}
