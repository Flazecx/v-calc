namespace Lueftungstool.Wpf.Models;

public sealed class TwoLineHeader
{
    public string Title { get; set; } = "";
    public string Unit { get; set; } = "";

    public TwoLineHeader() { }

    public TwoLineHeader(string title, string unit)
    {
        Title = title;
        Unit = unit;
    }
}
