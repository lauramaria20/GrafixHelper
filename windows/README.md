# Asistent Grafix

Aplicație Windows pentru pregătirea importurilor Grafix. Fluxul disponibil pregătește facturile e-Factura pentru Gestix. [Stadiul celor patru programe](input-coverage.md).

## Instalare

Deschideți **Asistent-Grafix-Setup-0.2.7.exe** și urmați pașii în limba română. Asistentul se instalează offline, pentru contul Windows curent, și apare pe desktop și în meniul Start. Instalatorul include .NET Desktop 10 LTS și bibliotecile WPF pentru Windows x86. Pe un PC x64, aplicația rulează în mod compatibil 32 de biți. Folosiți o ediție Windows 11 sau Windows 10 aflată în suport pentru .NET 10. [Versiuni Windows acceptate de Microsoft](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)

| Ce folosiți | Ce trebuie să aveți pe calculator |
| --- | --- |
| Asistentul, citirea bazelor MDB și pregătirea documentelor | Instalați asistentul și confirmați baza firmei. Citirea MDB folosește Jet OLE DB pe 32 de biți din Windows. Puteți pregăti documentele cu Office pe 32 sau 64 de biți ori pe un PC fără Office. |
| Introducerea documentelor în Grafix | Aplicația Grafix corespunzătoare, instalată și configurată local. Dacă acea ediție cere Access pe 32 de biți, trebuie să existe o instalare Office sau Access Runtime compatibilă. |

Compatibilitatea lansatorului depinde de ediția Grafix. Front-end-urile compilate pentru Access pe 32 de biți au nevoie de Access sau Access Runtime pe 32 de biți. Verificați compatibilitatea înainte de a adăuga Runtime lângă suita Office existentă. [Microsoft 365 Access Runtime](https://support.microsoft.com/en-us/access/download-and-install-microsoft-365-access-runtime)

Pentru actualizare, închideți asistentul și rulați noul instalator. Pentru dezinstalare, folosiți intrarea **Asistent Grafix** din lista de aplicații instalate în Windows. Dosarul de lucru se păstrează în `%LOCALAPPDATA%\GrafixHelper`.

Instalatorul este nesemnat. Windows poate afișa un avertisment despre editor. Folosiți copia primită de la persoana care întreține aplicația.

## Importul în Gestix

1. În **Conectează Grafix**, selectează scurtătura Gestix pe care o folosești. Asistentul caută scurtături și baze MDB locale.
2. Alege **Gestix → Documente de intrare · Factură furnizor**, confirmă firma și calea bazei, apoi apasă **Continuă la documente**. Dacă două baze au același CUI, confirmă calea exactă. În **Alege firma** poți selecta și un fișier MDB din alt folder.
3. Adaugă facturi **XML** sau **ZIP**. Fiecare factură eligibilă din arhivă apare separat în listă. Verifică datele și apasă **Pregătește XML pentru Gestix** sau **Pregătește un lot**.
4. În Gestix, selectează firma și perioada. În **Introducere date primare → Documente de intrare**, apasă **Import factura din fisier .xml (eFactura)**, selectează `Factura-import-Gestix.xml` din dosarul pregătit și verifică factura înainte de salvare. După salvare, folosește **Confirmă înregistrarea** în Asistent.

Asistentul exportă XML-ul original. Fișierele invalide și facturile cu un alt cumpărător sunt respinse. Dacă datele editate nu mai corespund originalului, pregătirea se oprește. Dosarele pregătite anterior rămân consultabile.

`Factura-demo.xml` este un exemplu pentru **Restaurant demonstrativ**, CUI **980000016**. Folosește o bază fictivă pentru probe de salvare în Gestix.


## Cod și verificare

Aplicația folosește C# și WPF. `src` conține proiectul, iar `tests` conține testele locale și exemplul fictiv. SDK-ul .NET 10 și compilatorul NSIS sunt necesare la construirea pachetului. `installer/Build-Installer.ps1` include implicit runtime-ul 10.0.15.

```powershell
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
dotnet restore .\tests\Checks.csproj --configfile .\NuGet.Config
dotnet run --project .\tests\Checks.csproj -c Release --no-restore
.\installer\Build-Installer.ps1 -Compiler C:\Tools\NSIS\makensis.exe -OutputDirectory .\build-0.2.7
```

Testele acoperă XML, ZIP, respingerea formatelor incompatibile, XML-ul original, compatibilitatea dosarelor vechi și interfața WPF în ambele teme. [Instrucțiuni pentru testele locale](ui-validation.md).
