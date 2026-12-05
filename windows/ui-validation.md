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

## Probă moderată, cu date fictive

Pregătiți un dosar de lucru de test cu o bază Gestix fictivă al cărei CUI este `980000016` și cu [Factura-demo.xml](tests/Factura-demo.xml). Puneți la dispoziție și o a doua firmă fictivă, pentru ca alegerea firmei să fie observabilă. Pentru proba de înregistrare folosiți o copie Gestix configurată exclusiv cu baza fictivă.

Dați fiecărui participant sarcina următoare, fără demonstrație prealabilă.

> Ai primit o factură pentru Restaurant demonstrativ. Pregătește-o pentru înregistrare în Gestix. Verifică factura cu fișierul primit și spune ce ai face după ce e pregătită.

| Moment | Ce observăm |
| --- | --- |
| Alegerea destinației | Alege Gestix, operațiunea de factură furnizor și firma corectă. Recunoaște unde poate verifica baza dacă vede două rezultate similare. |
| Lista goală și verificarea | Găsește adăugarea fișierelor, deschide originalul și poate arăta unde verifică furnizorul, totalul și produsele. |
| Pregătirea | Găsește butonul principal, poate explica mesajul de confirmare și poate identifica ce a fost generat. |
| Înregistrarea | Explică faptul că înregistrarea se face în Gestix și găsește comanda prin care confirmă în asistent după salvare. |

Repetați traseul cu o recepție incompletă, apoi cu un fișier sintetic eligibil pentru citirea cu AI, într-un mediu configurat pentru test. Observați dacă persoana găsește ce are de corectat sau cum oprește citirea. Pentru fiecare sarcină notați dacă a fost terminată independent, unde a ezitat și ce ajutor a fost necesar. Confirmați ajustările printr-o a doua încercare pe traseul afectat.
