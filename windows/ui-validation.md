# Validarea interfeței Asistent Grafix

## Inventarul fluxului

| Ecran | Comenzi | Când sunt disponibile |
| --- | --- | --- |
| Destinație | Program, operațiune, Vezi pașii în Grafix, Alege firma, Continuă la documente | Operațiunile depind de program. Continuarea cere o firmă și o bază confirmate. Documentele existente se pot redeschide separat. |
| Documente | Adaugă documente, tragere de fișiere, listă, Schimbă destinația | Adăugarea cere o destinație confirmată. Lista arată starea fiecărui document. În timpul citirii, se arată progresul și comanda de oprire. |
| Verificare | Original, datele destinației, câmpuri de factură sau câmpuri ghidate, Citește cu AI | Facturile folosesc tabelul de produse. Recepția din Gestix arată și datele de recepție. Comenzile de citire și separare urmează formatul și starea documentului. |
| Pregătire și înregistrare | Pregătește pentru Grafix, Pregătește un lot, Deschide dosarul pregătit, Deschide programul, Confirmă înregistrarea | Pregătirea rulează validările existente. Deschiderea dosarului și confirmarea cer o versiune pregătită care corespunde datelor curente. Lansarea folosește programul configurat. |
| Istoric și setări | Istoric, Conectează Grafix, Setări | Istoricul arată sesiunile și activitatea. Conectarea configurează lansatoarele. Setările acoperă aspectul și citirea cu AI. |

Acești pași se aplică în Gestix, Contix, Imobix și Salix. Factura de intrare și recepția folosesc editorul de factură. Celelalte operațiuni afișează câmpurile traseului ales și instrucțiunile pentru programul respectiv.

## Verificare în dezvoltare

Rulați aceste comenzi din rădăcina depozitului.

```powershell
dotnet run --project windows/tests/Checks.csproj -c Release
dotnet run --project windows/theme-tests/ThemeChecks.csproj -c Release
```

Suita WPF confirmă o firmă fictivă, adaugă două facturi bazate pe [Factura-demo.xml](tests/Factura-demo.xml), verifică editarea și selecția din tastatură, confirmarea și mesajele de stare. Suita de regresie verifică variantele de recepție, loturile, destinațiile și fișierele pregătite pentru cele patru programe, inclusiv citirea AI simulată.

Suita de regresie verifică ținta, argumentele și directorul de lucru ale scurtăturii fără a o lansa. Pentru proba de lansare efectivă, rulați aceeași comandă cu `-- --launch-shortcut` într-o sesiune interactivă. Windows poate cere confirmarea pentru scurtătura sintetică `Gestix 10.lnk`.
