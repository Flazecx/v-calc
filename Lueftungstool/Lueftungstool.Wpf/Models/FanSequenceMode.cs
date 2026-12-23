namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines how the fan output is shaped in response to the demand signal.
/// </summary>
public enum FanSequenceMode
{
    /// <summary>Discrete airflow stages (Betriebsstufen).</summary>
    Stufen,

    /// <summary>Continuously variable airflow (stufenlos / EC-driven).</summary>
    Stufenlos,

    /// <summary>Constant-pressure control (Konstantdruck).</summary>
    Konstantdruck,

    /// <summary>Variable-pressure curve control (KVR – kennliniengeführte Variante).</summary>
    KVR,
}
