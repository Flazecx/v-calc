using Xunit;

// Viele ViewModel-Tests laufen gegen Prozess-Singletons (z. B.
// AppNotificationService.Instance). Parallele Testklassen mutieren deren
// Zustand gleichzeitig und erzeugen sporadische Fehler ("Collection was
// modified"). Bis die Singletons per DI ersetzt sind (Roadmap Phase 2.2),
// laufen die Tests sequenziell — die Suite braucht ohnehin nur ~1 s.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
