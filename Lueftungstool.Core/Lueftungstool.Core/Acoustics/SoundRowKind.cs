namespace Lueftungstool.Core.Acoustics;

public enum SoundRowKind
{
    None = 0,
    Source = 1,
    Damper = 2,
    /// <summary>Eigengeräusch (Strömungsgeräusch) des Apparats — wirkt NACH der Dämpfung.</summary>
    Eigen = 3
}
