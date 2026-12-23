## Was wurde geändert?
<!-- Kurz und konkret: welche Dateien/Bereiche, welches Verhalten ändert sich. -->

- 

## Warum?
<!-- Kontext, verlinktes Issue. -->

Closes #

## Sicherheitstechnisch riskanteste Änderung
<!-- Welche einzelne Änderung birgt das größte Risiko und warum?
     z. B. Auth, Eingabevalidierung, Umgang mit Secrets, Dependencies,
     Datenbank-Migrationen, Berechtigungen, externe Aufrufe.
     Wenn kein erhöhtes Risiko: "Keine – rein interne/kosmetische Änderung". -->

- **Betroffener Bereich:** 
- **Art des Risikos:** 
- **Absicherung/Mitigation:** 

## Was sollte geprüft werden?
<!-- Konkrete Checkliste für den Reviewer/Tester. -->

- [ ] Tests laufen lokal & in CI grün
- [ ] Manuell getestet: 
- [ ] Keine Secrets/Keys/Tokens im Diff
- [ ] Eingaben werden validiert / keine neuen Injection-Flächen
- [ ] Abhängigkeiten aktuell & ohne bekannte Schwachstellen
- [ ] Fehlerfälle & Edge Cases bedacht

## Sonstiges Wichtiges
<!-- Breaking Changes, nötige Migrationen, Env-Variablen, Rollback-Plan,
     Doku-Updates, Feature-Flags, Deployment-Hinweise. -->

- Breaking Change: ja / nein
- Migration / neue Env-Var nötig: 
- Rollback-Plan: 
