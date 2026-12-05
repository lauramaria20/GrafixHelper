# Instalare Asistent Grafix

1. Deschideți **Asistent-Grafix-Setup-0.2.7.exe** și urmați pașii în limba română.
2. La final, lăsați bifat **Deschide Asistent Grafix**. Îl găsiți și pe desktop sau în meniul Start.
3. Apăsați **Conectează Grafix** pentru a găsi și confirma scurtăturile. După alegerea destinației, folosiți **Alege firma și baza…**. În **Setări** puteți adăuga cheia OpenAI pentru citirea cu AI. Modelul implicit la instalarea nouă este GPT-6.1 Terra.

Instalatorul include runtime-ul necesar asistentului. Se instalează pentru contul Windows curent și nu solicită drepturi de administrator. Asistentul citește bazele MDB cu Jet din Windows și pregătește documentele independent de Office. Pentru lansare, folosește aplicația Grafix și, când aceasta o cere, versiunea Access compatibilă deja instalată. Documentele și istoricul se păstrează în `%LOCALAPPDATA%\GrafixHelper`.

Pentru actualizare, închideți asistentul și deschideți noul instalator. Pentru dezinstalare, folosiți intrarea **Asistent Grafix** din lista de aplicații instalate în Windows. Datele de lucru se păstrează în dosarul local al asistentului.

Instalatorul nu are semnătură Authenticode. Windows poate afișa un avertisment despre editorul aplicației. Folosiți copia primită de la persoana care întreține aplicația.

## Surse

[Instrucțiuni pentru utilizatori](../README.md) · [Fluxuri și formate Grafix](../input-coverage.md)

Pictograma originală apare în aplicație și în scurtături. Fișierele de lucru sunt `src/Assets/AsistentGrafix.ico` și `src/Assets/AsistentGrafix.png`. Scriptul `make-icon.py` recreează ambele fișiere cu Python. `Build-Installer.ps1` publică programul și compilează instalatorul cu NSIS. [Descărcare NSIS](https://nsis.sourceforge.io/Download)

## Test local

Rulați `.\Test-InstallerLocally.ps1 -Compiler C:\Tools\NSIS\makensis.exe` de pe PC-ul de test. Scriptul compilează două pachete QA cu versiuni diferite din aceeași sursă și verifică instalarea x86, upgrade-ul, dezinstalarea și integritatea datelor fictive. Folosește un dosar temporar și o intrare de registru dedicată fiecărei rulări. Rezultatele verifică mecanismul de upgrade pentru aceste pachete QA.

Pentru verificarea Access x86, rulați `..\tests\Test-NativeAccessSmoke.ps1` din Windows PowerShell pe 32 de biți. Testul creează o bază MDB temporară, scrie un rând prin Access și verifică totalul salvat prin DAO.

### Copii pentru testarea front-end-urilor Grafix

Din Windows PowerShell pe 32 de biți, rulați `..\tests\New-NativeAccessFixtures.ps1` cu `-PublisherTemplates`, `-SalixCabinet` și `-ScratchDirectory`. Folosiți fișierele extrase din pachetele editorului, CAB-ul Salix original și un director de test nou. Scriptul verifică amprentele fișierelor sursă, creează firme fictive și rescrie legăturile din copii.

Rulați din nou scriptul cu `-VerifyExisting -ScratchDirectory` pentru auditul înainte și după o sesiune de test. Raportul include destinațiile verificate și amprentele inițiale și curente pentru MDE și MDB. Pregătirea și auditul folosesc DAO. Pentru lansare, folosiți un proces izolat care permite accesul la dosarul de test și blochează accesul la bazele reale, deoarece codul de pornire compilat poate modifica legăturile.

Edițiile vechi testate caută firme în `C:\Grafix`. Dacă această cale este liberă, se poate crea temporar un junction de la `C:\Grafix` către dosarul sintetic. Lansați în continuare Access izolat, cu front-end-ul din junction, directorul de lucru în junction și `System.mdw` din copia de test. Închideți instanțele de test și rulați auditul cu `-VerifyExisting -ScratchDirectory <dosar-sintetic> -LaunchAlias C:\Grafix` înainte de a elimina junction-ul. Auditul acceptă aliasul numai când acesta duce direct la dosarul sintetic. Verificați ținta și eliminați doar junction-ul, fără ștergere recursivă. Dacă `C:\Grafix` este deja ocupat, păstrați instalarea existentă și opriți acest scenariu de test.
