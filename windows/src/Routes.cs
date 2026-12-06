namespace GrafixHelper;

public sealed record EntryRoute(string Name, string App, string Label, string Screen, string Instructions, string[] Required,
    bool Invoice = false, bool NativeSource = false, string[]? SourceFields = null, string ExtractionHint = "")
{
    public string[] Extract => SourceFields ?? Required;
    public string Help => $"{Screen}\n{Instructions}";
}

public static class Routes
{
    public const string Receipt = "Achiziție cu recepție în Gestix";
    public const string Purchase = "Achiziție în Gestix";
    public const string Contix = "Pregătire pentru Contix";
    public const string Payment = "Gestix · Plată furnizor";
    public const string Journal = "Contix · Notă în jurnal";
    public const string Incoming = "Gestix → Introducere date primare → Documente de intrare";
    public const string Outgoing = "Gestix → Introducere date primare → Documente de ieșire";
    public const string EInvoiceImport = Incoming + " → Import factura din fisier .xml (eFactura)";

    static readonly EntryRoute[] Catalog =
    [
        new(Receipt, "Gestix", "Documente de intrare · Recepție (NIR)", Incoming + " → Notă de intrare recepție",
            "Adăugați sau importați factura, verificați gestiunea, articolul și cantitatea primită pe fiecare poziție. Salvați documentul înainte de a lista NIR-ul.", [], Invoice: true),
        new(Purchase, "Gestix", "Documente de intrare · Factură furnizor", Incoming,
            "Pentru un XML e-Factura eligibil folosiți «Import factura din fisier .xml (eFactura)». Pentru alte surse folosiți Adaugă și introduceți datele din fișă.", [], Invoice: true),
        new("Gestix · Ieșire de stoc", "Gestix", "Documente de ieșire · Ieșire de stoc", Outgoing + " → Adaugă",
            "Alegeți tipul documentului, apoi gestiunea și articolele. Verificați cantitățile și stocul disponibil.",
            ["Tip document", "Număr", "Data", "Gestiune", "Poziții"], SourceFields: ["Tip document", "Număr", "Data", "Poziții", "Client"],
            ExtractionHint: "Pentru Poziții, copiază fiecare articol cu cantitatea și unitatea. Include prețul de vânzare numai când este indicat explicit. Nu extrage costuri de achiziție."),
        new(Payment, "Gestix", "Documente de intrare · Plată furnizor", Incoming + " → Factura furnizorului → Plăți la documentul de intrare curent",
            "Găsiți factura furnizorului și introduceți plata în subformular. Alegeți registrul și verificați suma.",
            ["Furnizor", "Factura", "Data plății", "Număr plată", "Sumă", "Registru"],
            SourceFields: ["Furnizor", "Factura", "Data plății", "Număr plată", "Sumă", "Tip plată", "Monedă"],
            ExtractionHint: "Suma este suma plătită, nu totalul facturii. Folosește o înregistrare pentru fiecare plată identificabilă."),
        new("Gestix · Încasare client", "Gestix", "Documente de ieșire · Încasare client", Outgoing + " → Factura clientului → Editare încasări",
            "Găsiți factura clientului, selectați registrul și verificați tipul, data și suma încasării.",
            ["Client", "Factura", "Data încasării", "Număr încasare", "Sumă", "Registru"],
            SourceFields: ["Client", "Factura", "Data încasării", "Număr încasare", "Sumă", "Tip încasare", "Monedă"],
            ExtractionHint: "Suma este suma încasată, nu totalul facturii. Folosește o înregistrare pentru fiecare încasare identificabilă."),
        new("Gestix · Transfer XML între fișiere", "Gestix", "Export/import XML · Transfer Gestix",
            "Gestix → Export/import date in format .xml → Import date intrari iesiri din fisier .xml",
            "Selectați fișierul exportat din Gestix și verificați firma, gestiunile și articolele. Completați în fișă perioada și confirmarea sursei.",
            ["Perioadă", "Fișier exportat din Gestix"], NativeSource: true),
        new(Journal, "Contix", "Deschide jurnalul selectat · Notă contabilă",
            "Contix → Luna de lucru → Jurnal → Deschide jurnalul selectat",
            "Introduceți data și documentul, debitul, creditul, suma și explicația. Confirmați conturile în planul firmei.",
            ["Jurnal", "Data", "Număr document", "Cont debitor", "Cont creditor", "Sumă", "Explicație"],
            SourceFields: ["Data", "Număr document", "Cont debitor", "Cont creditor", "Sumă", "Explicație", "Partener", "TVA"],
            ExtractionHint: "Citește conturile și suma notei numai dacă apar explicit. O factură nu stabilește singură perechea de conturi sau suma fiecărei note."),
        new("Contix · Fișier de note contabile", "Contix", "Export/Import date · Fișier de note",
            "Contix → Export/Import date → Specificatii import note contabile / Specificatii import NC in valuta",
            "Verificați formatul în versiunea instalată și folosiți fișierul original compatibil. Confirmați firma, perioada și jurnalul.",
            ["Perioadă", "Jurnal", "Format confirmat în Contix"], NativeSource: true),
        new("Contix · Note din Gestix", "Contix", "Import date din Gestix", "Contix → Export/Import date → Import date din Gestix",
            "Exportați notele în Gestix. În Contix, selectați firma și luna, folosiți «1 - Prelucreaza datele», verificați previzualizarea și apoi «2 - Importa datele».",
            ["Perioadă", "Jurnal"], NativeSource: true),
        new("Contix · Note din Imobix", "Contix", "Import date din Imobix", "Contix → Export/Import date → Import date din Imobix",
            "Exportați notele din Imobix, selectați firma și luna în Contix și verificați notele generate înainte de a confirma importul.",
            ["Perioadă"], NativeSource: true),
        new("Contix · Note din Salix", "Contix", "Import date din Salix", "Contix → Export/Import date → Import date din Salix",
            "Exportați notele din Salix, selectați firma și luna în Contix și verificați notele generate înainte de a confirma importul.",
            ["Perioadă"], NativeSource: true),
        new("Imobix · Imobilizare", "Imobix", "Imobilizări", "Imobix → Imobilizări → Adaugă imobilizare",
            "Introduceți datele mijlocului fix. Verificați contul, codul de clasificare, durata și metoda de amortizare.",
            ["Denumire", "Număr inventar", "Data intrării", "Valoare", "Cod clasificare", "Durată", "Cont"],
            SourceFields: ["Denumire", "Număr inventar", "Data intrării", "Valoare", "Cod clasificare", "Durată", "Cont", "Partener", "Locație"],
            ExtractionHint: "Extrage câte o fișă pe mijloc fix identificabil. Nu atribui clasificări, durate de amortizare sau conturi care nu apar în sursă."),
        new("Imobix · Obiect de inventar", "Imobix", "Obiecte de inventar", "Imobix → Obiecte de inventar → Adaugă",
            "Confirmați obiectul, cantitatea, valoarea și locul de folosință înainte de salvare.",
            ["Denumire", "Data intrării", "Cantitate", "Valoare", "Locație"],
            SourceFields: ["Denumire", "Data intrării", "Cantitate", "Valoare", "Locație", "Număr inventar", "Partener"],
            ExtractionHint: "Extrage câte o fișă pentru fiecare obiect sau poziție de inventar identificabilă."),
        new("Salix · Angajat", "Salix", "Editare date personal", "Salix → Editare date personal → Adaugă angajat",
            "Verificați datele angajatului și contractului în fișa de personal înainte de salvare.",
            ["Nume angajat", "Referință internă", "Data angajării"],
            SourceFields: ["Nume angajat", "Referință internă", "Data angajării", "CNP", "Număr contract", "Funcție", "Departament", "Normă (ore/zi)"],
            ExtractionHint: "Extrage câte o fișă pentru fiecare angajat identificabil. Referința internă se citește doar dacă apare explicit."),
        new("Salix · Pontaj", "Salix", "Pontaj", "Salix → Pontaj → Luna de lucru → Angajat",
            "Verificați angajatul, perioada, orele și codurile pe zile față de original.",
            ["Angajat", "Lună", "Ore lucrate"],
            SourceFields: ["Angajat", "Lună", "Ore lucrate", "Zile (coduri/ore)", "Ore suplimentare", "Ore de noapte"],
            ExtractionHint: "Extrage câte o fișă pentru fiecare angajat și lună. Pentru zile, păstrează numărul zilei și codul sau orele înscrise."),
        new("Salix · Drepturi salariale", "Salix", "Vizualizare drepturi și obligații salariale",
            "Salix → Luna de lucru → Vizualizare drepturi si obligatii salariale → Angajat",
            "Confirmați luna și angajatul. Verificați sporurile și reținerile înainte de recalculare.",
            ["Angajat", "Lună", "Drepturi și rețineri"],
            ExtractionHint: "Extrage câte o fișă pentru fiecare angajat și lună. În Drepturi și rețineri indică eticheta și suma fiecărei poziții. Nu recalcula taxele."),
        Other("Gestix"), Other("Contix"), Other("Imobix"), Other("Salix"),
        new(Contix, "Contix", "Pregătire pentru Contix (dosare anterioare)", "Contix → Export/Import date → Import date din Gestix",
            "Dacă factura este în Gestix, exportați notele din Gestix și verificați firma, luna, jurnalul și previzualizarea în Contix.", [], Invoice: true)
    ];

    static EntryRoute Other(string app) => new($"{app} · Alt ecran", app, "Alt ecran (fișă manuală)", app,
        "Completați numele ecranului și indicați câmpurile pe care le veți introduce.",
        ["Ecran Grafix", "Scopul înregistrării"], SourceFields: []);

    public static IReadOnlyList<string> Applications { get; } = ["Gestix", "Contix", "Imobix", "Salix"];

    public static EntryRoute[] ForApp(string app) => Catalog.Where(route => route.App == app).ToArray();

    public static IEnumerable<EntryRoute> IntakeFor(string app) => ForApp(app).Where(route => route.Name != Contix);

    public static IEnumerable<EntryRoute> ImportFor(string app) => ForApp(app).Where(route => CanImport(route.Name));

    public static bool CanImport(string route) => route == Purchase;

    public static EntryRoute Find(string route) => Catalog.FirstOrDefault(entry => entry.Name == route) ?? Catalog[0];

    public static bool CanProjectInvoice(string route) => route is Payment or Journal;

    public static List<EntryField> ProjectInvoice(string route, Invoice invoice, string source)
    {
        var fields = new List<EntryField>();
        void Copy(string name, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) fields.Add(new EntryField { Name = name, Value = value, Source = source });
        }
        if (route == Payment)
        {
            Copy("Furnizor", invoice.Supplier);
            Copy("Factura", invoice.Number);
        }
        if (route == Journal)
        {
            Copy("Număr document", invoice.Number);
            Copy("Data", invoice.Date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "");
            Copy("Partener", invoice.Supplier);
        }
        return fields;
    }
}
