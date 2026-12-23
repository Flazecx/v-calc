namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Art der Lüftungsanlage — bestimmt, welche Medien-Pfade im Schema dargestellt werden.
/// </summary>
public enum AnlagenArt
{
    /// <summary>Bidirektional: Zu- und Abluft (AUL/ZUL + ABL/FOL), WRG möglich. Standard.</summary>
    ZuUndAbluft,

    /// <summary>Unidirektional: nur Zuluft (Pfad AUL → ZUL), kein Abluft/Fortluft, kein WRG.</summary>
    NurZuluft,

    /// <summary>Unidirektional: nur Abluft (Pfad ABL → FOL), kein Aussen-/Zuluft, kein WRG.</summary>
    NurAbluft
}
