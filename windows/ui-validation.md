# Validarea interfeței Asistent Grafix

## Inventarul fluxului

| Ecran | Comenzi | Când sunt disponibile |
| --- | --- | --- |
| Destinație | Program, operațiune, Vezi pașii în Grafix, Alege firma, Continuă la documente | Operațiunile depind de program. Continuarea cere o firmă și o bază confirmate. Documentele existente se pot redeschide separat. |
| Documente | Adaugă documente, tragere de fișiere, listă, Schimbă destinația | Adăugarea de facturi XML și ZIP cere o destinație confirmată. Lista arată starea fiecărei facturi. |
| Verificare | Original, datele destinației, factură și produse | Datele sunt comparate cu e-Factura. Dosarele anterioare rămân consultabile. |
| Pregătire și înregistrare | Pregătește XML pentru Gestix, Pregătește un lot, Deschide dosarul pregătit, Deschide Gestix, Confirmă înregistrarea | Pregătirea cere ca datele să corespundă XML-ului. Deschiderea dosarului și confirmarea cer o versiune curentă. |
| Istoric și setări | Istoric, Conectează Grafix, Setări | Istoricul arată sesiunile și activitatea. Conectarea configurează lansatoarele. Setările includ aspectul și configurația OpenAI păstrată pentru compatibilitate. |

Fluxul activ este importul e-Factura în Gestix. [Matricea de acoperire](input-coverage.md) urmărește funcțiile identificate și probele rămase pentru toate cele patru programe.

## Verificare în dezvoltare

Rulați aceste comenzi din rădăcina depozitului.

```powershell
dotnet run --project windows/tests/Checks.csproj -c Release
dotnet run --project windows/theme-tests/ThemeChecks.csproj -c Release
```

Suita WPF confirmă o firmă fictivă, adaugă două facturi bazate pe [Factura-demo.xml](tests/Factura-demo.xml), verifică editarea și selecția din tastatură, confirmarea și mesajele de stare. Suita de regresie verifică variantele de recepție, loturile, destinațiile și fișierele pregătite pentru cele patru programe, inclusiv citirea AI simulată.

Suita de regresie verifică ținta, argumentele și directorul de lucru ale scurtăturii fără a o lansa. Pentru proba de lansare efectivă, rulați aceeași comandă cu `-- --launch-shortcut` într-o sesiune interactivă. Windows poate cere confirmarea pentru scurtătura sintetică `Gestix 10.lnk`.
