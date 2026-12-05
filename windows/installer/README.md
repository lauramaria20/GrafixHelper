# Instalare Asistent Grafix

1. Deschideți **Asistent-Grafix-Setup-0.2.5.exe** și urmați pașii în limba română.
2. La final, lăsați bifat **Deschide Asistent Grafix**. Îl găsiți și pe desktop sau în meniul Start.
3. Apăsați **Conectează Grafix** pentru a găsi și confirma scurtăturile. După alegerea destinației, folosiți **Alege firma și baza…**. În **Setări** puteți adăuga cheia OpenAI pentru citirea cu AI.

Instalatorul include runtime-ul necesar asistentului. Se instalează pentru contul Windows curent și nu solicită drepturi de administrator. Programul folosește aplicațiile Grafix și Access deja instalate. Asistentul păstrează documentele și istoricul în `%LOCALAPPDATA%\GrafixHelper`.

Pentru actualizare, închideți asistentul și deschideți noul instalator. Pentru dezinstalare, folosiți intrarea **Asistent Grafix** din lista de aplicații instalate în Windows. Datele de lucru se păstrează în dosarul local al asistentului.

Instalatorul nu are semnătură Authenticode. Windows poate afișa un avertisment despre editorul aplicației. Folosiți copia primită de la persoana care întreține aplicația.

## Surse

[Instrucțiuni pentru utilizatori](../README.md) · [Fluxuri și formate Grafix](../input-coverage.md)

Pictograma originală apare în aplicație și în scurtături. Fișierele de lucru sunt `src/Assets/AsistentGrafix.ico` și `src/Assets/AsistentGrafix.png`. Scriptul `make-icon.py` recreează ambele fișiere cu Python. `Build-Installer.ps1` publică programul și compilează instalatorul cu NSIS. [Descărcare NSIS](https://nsis.sourceforge.io/Download)
