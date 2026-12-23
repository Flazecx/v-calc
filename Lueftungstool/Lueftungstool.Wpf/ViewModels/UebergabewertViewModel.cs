using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Ein Wert, den ein Programmteil von einem anderen übernimmt, zum Beispiel der Gesamtdruck
/// aus dem Druckverlust-Tab in der Energiebewertung. Er sagt, woher er kommt, und lässt sich
/// durch einen eigenen Wert ersetzen; die Übernahme lässt sich jederzeit wieder einschalten.
/// <para>
/// Bedienung wie beim Volumenstrom der Druckverlust-Zeilen: Ein von Hand eingetragener Wert
/// schaltet die Übernahme aus, das Häkchen schaltet sie wieder ein.
/// </para>
/// </summary>
public partial class UebergabewertViewModel : ObservableObject
{
    private readonly Func<double> _quelle;
    private readonly string _herkunft;
    private readonly Func<string>? _herkunftQuelle;
    private readonly Func<bool> _verfuegbar;
    private readonly int _nachkommastellen;
    private readonly double _maximum;
    private readonly bool _nullErlaubt;

    private double _eigenerWert;
    private bool _eingabeLaeuft;

    // zuletzt gemeldeter Stand – gemeldet wird nur, was sich für die Anzeige geändert hat
    private double _gemeldeteEingabe = double.NaN;
    private string _gemeldeterText = "";
    private bool _gemeldetVerfuegbar = true;

    /// <summary>Was übernommen wird, z. B. «Gesamtdruck Zuluft».</summary>
    public string Bezeichnung { get; }

    /// <summary>Einheit, z. B. «Pa».</summary>
    public string Einheit { get; }

    /// <summary>
    /// Woher der Wert kommt, z. B. «Druckverlust-Tab». Kann vom Stand der Anlage abhängen
    /// (z. B. «Ventilator im Schema» oder «Startwert, kein Ventilator im Schema»).
    /// </summary>
    public string Herkunft => _herkunftQuelle?.Invoke() ?? _herkunft;

    /// <summary>Beschriftung des Eingabefelds, z. B. «Gesamtdruck Zuluft [Pa]:».</summary>
    public string Titel => $"{Bezeichnung} [{Einheit}]:";

    /// <summary>
    /// Der Wert wird übernommen (true) oder ist ein eigener Wert des Anwenders (false).
    /// </summary>
    [ObservableProperty] private bool automatisch = true;

    /// <summary>Wird ausgelöst, wenn sich der wirksame Wert durch eine Eingabe ändert.</summary>
    public event Action? Geaendert;

    /// <param name="bezeichnung">was übernommen wird.</param>
    /// <param name="einheit">Einheit des Werts.</param>
    /// <param name="herkunft">woher der Wert kommt.</param>
    /// <param name="quelle">liefert den aktuellen Wert der Quelle.</param>
    /// <param name="verfuegbar">
    /// false, wenn es den Wert in dieser Anlage nicht gibt (z. B. Abluft in einer reinen
    /// Zuluftanlage). Dann gilt immer der Wert der Quelle, ein eigener Wert wirkt nicht.
    /// </param>
    /// <param name="nachkommastellen">Stellen der Anzeige; gerechnet wird ungerundet.</param>
    /// <param name="maximum">grösster zulässiger Wert (z. B. 100 bei Prozenten).</param>
    /// <param name="herkunftQuelle">liefert die Herkunft, wenn sie vom Stand der Anlage abhängt.</param>
    /// <param name="nullErlaubt">
    /// false für Werte, die nicht null sein können (Wirkungsgrad): eine eingetragene 0 ist dann
    /// keine Angabe, es gilt wieder der Wert der Quelle.
    /// </param>
    public UebergabewertViewModel(
        string bezeichnung, string einheit, string herkunft,
        Func<double> quelle, Func<bool>? verfuegbar = null, int nachkommastellen = 0,
        double maximum = double.PositiveInfinity,
        Func<string>? herkunftQuelle = null,
        bool nullErlaubt = true)
    {
        Bezeichnung = bezeichnung;
        Einheit = einheit;
        _herkunft = herkunft;
        _herkunftQuelle = herkunftQuelle;
        _quelle = quelle;
        _verfuegbar = verfuegbar ?? (() => true);
        _nachkommastellen = Math.Clamp(nachkommastellen, 0, 6);
        _maximum = maximum > 0 ? maximum : double.PositiveInfinity;
        _nullErlaubt = nullErlaubt;
        // Die Quelle wird hier bewusst noch nicht gelesen: beim Aufbau der Anlage ist sie
        // unter Umständen noch nicht bereit. Der erste Stand kommt mit Aktualisieren().
    }

    /// <summary>Aktueller Wert der Quelle.</summary>
    public double Quellwert => Bereinigt(_quelle());

    /// <summary>Den Wert gibt es in dieser Anlage.</summary>
    public bool Verfuegbar => _verfuegbar();

    /// <summary>Es gilt ein eigener Wert des Anwenders.</summary>
    public bool IstEigenerWert => Verfuegbar && !Automatisch;

    /// <summary>Wert, mit dem gerechnet wird (ungerundet).</summary>
    public double Wert => IstEigenerWert ? _eigenerWert : Quellwert;

    /// <summary>Eigener Wert für die Projektdatei; null = der Wert wird übernommen.</summary>
    public double? EigenerWert => Automatisch ? null : _eigenerWert;

    /// <summary>
    /// Für das Eingabefeld: der wirksame Wert. Ein übernommener Wert steht auf die Anzeige
    /// gerundet da; ein eigener Wert so, wie er eingegeben wurde – gezeigt wird die Zahl, mit
    /// der gerechnet wird. Eine Eingabe macht
    /// ihn zum eigenen Wert und schaltet die Übernahme aus.
    /// </summary>
    public double Eingabe
    {
        get => IstEigenerWert
            ? Math.Round(_eigenerWert, Math.Max(_nachkommastellen, 3), MidpointRounding.AwayFromZero)
            : Math.Round(Wert, _nachkommastellen, MidpointRounding.AwayFromZero);
        set
        {
            var v = Bereinigt(value);

            // Ein Wert, der nicht null sein kann: 0 ist keine Angabe, es gilt wieder die Quelle.
            if (!_nullErlaubt && !(v > 0))
            {
                if (Automatisch) Melden(immer: true);   // das Feld zeigt wieder den übernommenen Wert
                else Automatisch = true;                // meldet und rechnet neu
                return;
            }

            // Dieselbe Zahl, die schon dasteht: keine Eingabe, die Übernahme bleibt.
            if (Automatisch && Math.Round(v, _nachkommastellen) == Math.Round(Quellwert, _nachkommastellen))
                return;

            _eigenerWert = v;
            if (Automatisch)
            {
                _eingabeLaeuft = true;
                try { Automatisch = false; }
                finally { _eingabeLaeuft = false; }
            }
            Melden(immer: true);
            Geaendert?.Invoke();
        }
    }

    /// <summary>
    /// Woher der wirksame Wert kommt, z. B. «aus Druckverlust-Tab» oder
    /// «eigener Wert · Druckverlust-Tab: 380 Pa».
    /// </summary>
    public string Herkunftstext
    {
        get
        {
            if (!Verfuegbar) return "in dieser Anlage nicht vorhanden";
            return Automatisch
                ? $"aus {Herkunft}"
                : $"eigener Wert · {Herkunft}: {Formatiert(Quellwert)} {Einheit}";
        }
    }

    /// <summary>
    /// Kurzangabe für Bericht und Projektprüfung, z. B.
    /// «Gesamtdruck Zuluft 450 Pa (Druckverlust-Tab: 380 Pa)»; leer, wenn der Wert übernommen wird.
    /// </summary>
    public string EigenerWertText => IstEigenerWert
        ? $"{Bezeichnung} {Formatiert(_eigenerWert)} {Einheit} ({Herkunft}: {Formatiert(Quellwert)} {Einheit})"
        : "";

    /// <summary>Setzt den Stand aus der Projektdatei: null = übernehmen, sonst eigener Wert.</summary>
    public void SetzeEigenenWert(double? wert)
    {
        if (wert is double v && double.IsFinite(v) && (v > 0 || (_nullErlaubt && v == 0)))
        {
            _eigenerWert = v;
            _eingabeLaeuft = true;
            try { Automatisch = false; }
            finally { _eingabeLaeuft = false; }
        }
        else
        {
            Automatisch = true;
        }
        Melden(immer: true);
    }

    /// <summary>
    /// Die Quelle kann sich geändert haben: Anzeige nachführen. Gemeldet wird nur, wenn sich
    /// für die Anzeige etwas geändert hat.
    /// </summary>
    public void Aktualisieren() => Melden(immer: false);

    partial void OnAutomatischChanged(bool value)
    {
        if (_eingabeLaeuft) return;

        // Häkchen von Hand entfernt: der eigene Wert beginnt beim angezeigten Wert der Quelle.
        if (!value)
            _eigenerWert = Math.Round(Quellwert, _nachkommastellen);

        Melden(immer: true);
        Geaendert?.Invoke();
    }

    private void Melden(bool immer)
    {
        var eingabe = Eingabe;
        var text = Herkunftstext;
        var verfuegbar = Verfuegbar;

        if (!immer && eingabe == _gemeldeteEingabe && text == _gemeldeterText && verfuegbar == _gemeldetVerfuegbar)
            return;

        MerkeStand();
        OnPropertyChanged(nameof(Eingabe));
        OnPropertyChanged(nameof(Wert));
        OnPropertyChanged(nameof(Quellwert));
        OnPropertyChanged(nameof(Herkunftstext));
        OnPropertyChanged(nameof(IstEigenerWert));
        OnPropertyChanged(nameof(EigenerWertText));
        OnPropertyChanged(nameof(Verfuegbar));
    }

    private void MerkeStand()
    {
        _gemeldeteEingabe = Eingabe;
        _gemeldeterText = Herkunftstext;
        _gemeldetVerfuegbar = Verfuegbar;
    }

    private string Formatiert(double wert)
        => wert.ToString(_nachkommastellen == 0 ? "N0" : "N" + _nachkommastellen);

    private double Bereinigt(double wert)
        => double.IsFinite(wert) && wert > 0 ? Math.Min(wert, _maximum) : 0.0;
}
