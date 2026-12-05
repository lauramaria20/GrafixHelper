# Asistent Grafix

Aplicație Windows pentru pregătirea documentelor în Gestix, Contix, Imobix și Salix.

## Instalare

Deschideți **Asistent-Grafix-Setup-0.2.7.exe** și urmați pașii în limba română. Asistentul se instalează offline, pentru contul Windows curent, și apare pe desktop și în meniul Start. Instalatorul include .NET Desktop 10 LTS și bibliotecile WPF pentru Windows x86. Pe un PC x64, aplicația rulează în mod compatibil 32 de biți. Folosiți o ediție Windows 11 sau Windows 10 aflată în suport pentru .NET 10. [Versiuni Windows acceptate de Microsoft](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)

| Ce folosiți | Ce trebuie să aveți pe calculator |
| --- | --- |
| Asistentul, citirea bazelor MDB și pregătirea documentelor | Instalați asistentul și confirmați baza firmei. Citirea MDB folosește Jet OLE DB pe 32 de biți din Windows. Puteți pregăti documentele cu Office pe 32 sau 64 de biți ori pe un PC fără Office. |
| Citirea cu AI a fotografiilor sau fișierelor PDF | Conexiune la internet și o cheie OpenAI, introdusă în **Setări**. |
| Introducerea documentelor în Grafix | Aplicația Grafix corespunzătoare, instalată și configurată local. Dacă acea ediție cere Access pe 32 de biți, trebuie să existe o instalare Office sau Access Runtime compatibilă. |

Compatibilitatea lansatorului depinde de ediția Grafix. Front-end-urile compilate pentru Access pe 32 de biți au nevoie de Access sau Access Runtime pe 32 de biți. Verificați compatibilitatea înainte de a adăuga Runtime lângă suita Office existentă. [Microsoft 365 Access Runtime](https://support.microsoft.com/en-us/access/download-and-install-microsoft-365-access-runtime)

Pentru actualizare, închideți asistentul și rulați noul instalator. Pentru dezinstalare, folosiți intrarea **Asistent Grafix** din lista de aplicații instalate în Windows. Dosarul de lucru se păstrează în `%LOCALAPPDATA%\GrafixHelper`.

Instalatorul este nesemnat. Windows poate afișa un avertisment despre editor. Folosiți copia primită de la persoana care întreține aplicația.

## Începeți

1. Porniți **Asistent Grafix** de pe desktop sau din meniul Start.
2. Apăsați **Conectează Grafix**. Asistentul caută scurtături pe desktop și în meniul Start, inclusiv cele comune tuturor utilizatorilor. Confirmați scurtătura pentru fiecare aplicație pe care o folosiți. Când apar mai multe scurtături, selectați-o pe cea cu care lucrați. Folosiți **Alege…** dacă scurtătura este în alt folder. Apăsați **Salvează conexiunile**.
3. În **Alege destinația documentelor**, selectați programul (**Gestix**, **Contix**, **Imobix** sau **Salix**) și operațiunea. Apăsați **Alege firma…**, verificați numele, CUI-ul și calea fișierului, apoi apăsați **Folosește această bază**. Detaliile despre import se găsesc la **Vezi pașii în Grafix**. Apăsați **Continuă la documente**.
4. Apăsați **Adaugă documente** sau trageți fișierele în fereastră. Facturile UBL eligibile din XML și ZIP se citesc local. Pentru PDF, imagini și foi de calcul, confirmați o singură dată citirea întregului lot cu cheia OpenAI introdusă în **Setări**. Se citesc până la trei fișiere în paralel și rezultatele complete se salvează pe măsură ce sosesc.
5. Verificați fiecare propunere. Pentru recepție vedeți toate produsele și completați articolul Gestix, cantitatea primită, gestiunea și data recepției. Pentru o plată, verificați factura, data, referința și suma plătită. Folosiți **Pregătește pentru Grafix** sau **Pregătește un lot** după verificare.

## Firme și baze de date

În **Conectează Grafix**, alegeți executabilul, scurtătura sau fișierul de pornire Access pentru fiecare aplicație. Pentru `MSACCESS.EXE`, asistentul caută scurtătura aplicației alese pe desktop și în meniul Start. În **Alege firma**, lista arată fișierele `.mdb` identificate în instalare și în folderul produsului, de exemplu `GestixDB`. Asistentul citește bazele pentru a verifica structura, numele firmei și CUI-ul.

Pentru o bază aflată în alt folder sau în rețea, folosiți **Alege fișier .mdb…**. Dacă baza cere un grup de lucru, asistentul folosește grupul descoperit în instalare sau fișierul `System.mdw` din profil când acesta există. Pe un PC proaspăt configurat, puteți selecta grupul livrat cu instalarea Grafix prin **Grup de lucru .mdw…**, apoi alegeți baza firmei.

Când o firmă are două fișiere cu același CUI, lista le afișează separat, cu căile complete. Calea confirmată se păstrează în fiecare document și se afișează în fișa pregătită. Înainte de a încărca un lot, asistentul recitește baza și verifică CUI-ul. Dacă un XML de achiziție are un alt cumpărător, asistentul refuză fișierul și afișează firma de destinație.

## Cum ajung datele în Grafix

Butonul **Deschide Gestix / Contix / Imobix / Salix** lansează aplicația. Fișa `Verificare.html` arată ecranul și câmpurile de verificat. Selectați firma și perioada corecte în Grafix înainte de salvare.

| Destinație | Ce faceți în Grafix |
| --- | --- |
| Factură de intrare sau NIR din XML e-Factura | În **Gestix → Introducere date primare → Documente de intrare**, apăsați **Import factura din fisier .xml (eFactura)** și selectați `Factura-import-Gestix.xml` din dosarul pregătit. Verificați furnizorul, gestiunea, articolele și cantitățile, apoi salvați. Pentru NIR, listați nota de intrare recepție după salvare. |
| NIR sau factură de intrare din poză sau PDF | În **Documente de intrare**, folosiți **Adaugă** și introduceți antetul și pozițiile din fișă. Salvați documentul și listați NIR-ul dacă este cazul. |
| Transfer XML Gestix și importuri Contix | Folosiți comanda de import indicată în fișă cu fișierul original compatibil sau cu exportul produs de Gestix, Imobix ori Salix. Pentru **Import date din Gestix** în Contix, selectați firma și luna, prelucrați datele, verificați previzualizarea și confirmați importul. |
| Notă în jurnal, plăți, încasări, imobilizări, obiecte de inventar sau Salix | Deschideți ecranul din fișă, completați câmpurile acolo și salvați în Grafix. Pentru pontaj, verificați angajatul, luna și valorile pe zile. |

Pentru o factură UBL verificată, asistentul pregătește XML-ul original dacă valorile facturii corespund sursei. O recepție cu dată sau cantități diferite se pregătește ca fișă. După ce verificați salvarea în Grafix, folosiți **Confirmă înregistrarea** pentru a nota referința.

## Mai multe documente dintr-un fișier

Un ZIP poate conține mai multe facturi UBL tip 380, câte una în fiecare XML. Fiecare apare în listă și poate avea propria operațiune. Pentru PDF sau imagini, AI propune gruparea pe pagini sau zone. Verificați separarea după original. Pentru a completa alt document din aceeași sursă, folosiți **Adaugă document din același fișier** și indicați paginile sau zona.

## Limite de import

- Aplicația păstrează originalul, verifică CUI-ul cumpărătorului și semnalează facturile duplicate din dosar. Verificarea sigiliului și a schemelor RO-CIUS rămâne în lucru. Pentru formate alternative, fișierul poate fi păstrat și folosit pe un traseu ghidat.
- Salvarea și NIR-ul se fac în Grafix. Traseele din cele patru aplicații au fișe ghidate. Pentru importurile native, folosiți fișierul original dacă respectă formatul versiunii instalate. Asistentul nu scrie direct în bazele Grafix.
- Fiecare citire AI trimite către OpenAI fișierul selectat integral. Citirea poate consuma credit API. Procesarea foilor de calcul acoperă cel mult primele 1.000 de rânduri pe foaie; comparați cu documentul original. MDB, ACCDB, DBF și TIFF se pot păstra pentru trasee ghidate. [OpenAI file input documentation](https://developers.openai.com/api/docs/guides/file-inputs)

## Test fără date reale

`Factura-demo.xml` din pachet este un fișier de test. Firma se numește **Restaurant demonstrativ**, CUI-ul ei este **980000016**, iar furnizorul facturează **2,5 kg de făină**. Folosiți o gestiune de test, articolul **Făină albă**, data 03.02.2025 și 2,5 kg primiți pentru a pregăti XML-ul original. Dacă introduceți 2 kg primiți, asistentul pregătește doar fișa pentru introducere ghidată. Folosiți o firmă de test pentru orice probă în Grafix.

## Cod și verificare

Aplicația folosește C# și WPF. `src` conține proiectul, iar `tests` conține testele locale și exemplul fictiv. SDK-ul .NET 10 și compilatorul NSIS sunt necesare la construirea pachetului. `installer/Build-Installer.ps1` include implicit runtime-ul 10.0.15.

```powershell
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
dotnet restore .\tests\Checks.csproj --configfile .\NuGet.Config
dotnet run --project .\tests\Checks.csproj -c Release --no-restore
.\installer\Build-Installer.ps1 -Compiler C:\Tools\NSIS\makensis.exe -OutputDirectory .\build-0.2.7
```

Testele verifică ZIP-ul cu două facturi, separarea din răspunsuri AI simulate, exportul XML original pentru factura aleasă, diferențele la recepție și fișele ghidate pentru cele patru aplicații. Citirea live necesită cheia utilizatorului. Salvarea în Grafix trebuie verificată pe o firmă fictivă în versiunea folosită.

La o instalare nouă, modelul implicit pentru citirea cu AI este GPT-6.1 Terra (`gpt-6.1-terra`). Cheia API se configurează în **Setări → Citire cu AI** pe fiecare PC.

Pentru verificarea AI live pe acest PC, rulați `dotnet run --project .\tests\Checks.csproj -c Release -- --live-ai`. Comanda folosește cheia din `OPENAI_API_KEY` sau din Windows Credential Manager și trimite către OpenAI doar cele trei exemple de pontaj fictiv incluse în teste. Verifică rezultatele și redeschide dosarul temporar pentru a confirma persistarea propunerilor.
