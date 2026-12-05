# GFX-01 — Deschiderea bazei MDB pentru NIR

Reproduceți eroarea DAO pe baza Gestix. Remediați cauza și verificați citirea și reverificarea bazelor pentru Gestix, Contix, Imobix și Salix.

DAO folosea grupul Jet implicit. Pe acest PC, acel grup nu poate citi tblFirma în Gestix și Imobix. În lipsa unui grup explicit, citirea folosește System.mdw din profilul Access. Verificarea x86 a trecut pentru cele patru aplicații pe baze fictive și pentru bazele locale Gestix, Contix și Salix. Exemplul Imobix local a fost citit și respins la validare deoarece CUI-ul este 0.
