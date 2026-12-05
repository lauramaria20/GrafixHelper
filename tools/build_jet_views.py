"""Build shareable summaries from an Inspect-JetCatalog.ps1 SQL capture."""

from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path


SELECTION = {
    "Contix10.mde": (
        "u_qryBalanta", "qryPreBalanta", "qryBalanta", "qryIVC_2_InchidereVenituri",
        "qryImportDate", "qryImportDateImo", "qryImportDateSal", "qryImportNoteContabile_3_NC",
        "qryD394_12_facturi", "qryBalantaD406",
    ),
    "Gestix10.mde": (
        "qrySitStocuriIntrari", "qrySitStocuriIesiri", "qrySitStocuri2", "Pre_RegistrulStocurilor",
        "qryExportIncasari", "qryExportPlati", "qryEFactura_1_Invoice", "qryEFactura_7_InvoiceLine",
        "qry_EF_AdaugaFactura", "v2_ET01_eTransport",
    ),
    "Imobix10.mde": ("qryCalcAmoLunara", "qryAmoLunaraValRezid2", "qry_u_NC", "qryNC_Export", "qryNC_Export_Oper"),
    "Salix10.mde": ("qryGenState1", "qryGenState2_2018", "qryAsiguratiStatPlata", "u_mtqryExportNC"),
    "Update_Gestix.mde": ("qryUpd_tblRegCas47_1", "qryUpd_tblRegCas47_2", "qryUpdate_tblIncasari48"),
    "Update_Imobix.mde": ("qryUpd_tblCodClasif", "qryUpd_tblObInv"),
    "Update_Salix.mde": ("qryUpd_tblFirma39", "qryUpd_tblPersonal39", "qryUpd_tblSal34"),
}

BACKENDS = ("contixBE.mdb", "gestixBE.mdb", "ImobixBE.mdb", "salixBE.mdb")
TYPES = {1: "Boolean", 2: "Byte", 3: "Integer", 4: "Long", 5: "Currency", 6: "Single",
         7: "Double", 8: "Date/Time", 9: "Binary", 10: "Text", 11: "Long Binary/OLE", 12: "Memo", 15: "GUID"}


def evidence_summary(capture):
    selected = capture["artifacts"]
    exact = {document["path"]: document for document in selected}
    traces = []
    for name, query_names in SELECTION.items():
        artifact = exact[name]
        queries = {entry["name"]: entry for entry in artifact["catalog"]["queries"]}
        for query_name in query_names:
            query = queries[query_name]
            sql = query["sql"]
            traces.append({"artifact": name, "artifactSha256": artifact["sha256"], "name": query_name,
                           "typeCode": query["typeCode"], "sqlSha256Utf8": sha256(sql.encode()).hexdigest(), "sql": sql})
    for artifact in selected:
        if artifact.get("catalog"):
            for query in artifact["catalog"]["queries"]:
                query.pop("sql", None)
    capture["querySqlIncluded"] = False
    return capture, {"method": "Selected stored DAO QueryDef SQL, unexecuted", "queries": traces}


def dictionary(catalog):
    result = ["# Jet back-end data dictionary", "",
              "These are the four root `*BE.mdb` catalogs, read without exporting data rows. Field names, DAO types and primary index columns below come from the database definitions. A missing definition remains unknown. User-facing meanings are in the four walkthroughs.",
              "", "Complete index definitions, field sizes, required flags, and relationships are in the [Jet catalog evidence](../evidence/jet-catalog.json)."]
    by_name = {item["path"]: item for item in catalog["artifacts"]}
    for name in BACKENDS:
        artifact = by_name[name]
        result += ["", f"## {name}", "", f"SHA-256 `{artifact['sha256']}`", "",
                   "| Table | Primary index fields | Columns |", "| --- | --- | --- |"]
        for table in artifact["catalog"]["tables"]:
            indexes = table["indexes"]
            fields = table["fields"]
            primary = [field for idx in (indexes or []) if idx["primary"] for field in idx["fields"]]
            key = ", ".join(f"`{part}`" for part in primary) if primary else ("Unavailable" if indexes is None else "—")
            columns = ", ".join(f"`{field['name']}` ({TYPES.get(field['typeCode'], field['typeCode'])})"
                                for field in fields) if fields is not None else "Unavailable through this DAO connection"
            result.append(f"| `{table['name']}` | {key} | {columns} |")
    return "\n".join(result) + "\n"


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path)
    parser.add_argument("project", type=Path)
    args = parser.parse_args()
    capture = json.loads(args.capture.read_text(encoding="utf-8-sig"))
    catalog, traces = evidence_summary(capture)
    (args.project / "evidence" / "jet-catalog.json").write_text(
        json.dumps(catalog, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")
    (args.project / "evidence" / "query-traces.json").write_text(
        json.dumps(traces, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (args.project / "docs" / "schema.md").write_text(dictionary(catalog), encoding="utf-8")


if __name__ == "__main__":
    main()
