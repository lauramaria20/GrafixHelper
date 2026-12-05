from contextlib import closing
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[1]


class Workflows(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.db = Path(self.directory.name) / "reference.sqlite3"
        self.demo = self.call("demo")

    def call(self, *command, data=None, expected=0):
        args = [sys.executable, "-m", "grafix", "--db", str(self.db), *command]
        if data is not None:
            args += ["--input", "-"]
        run = subprocess.run(args, cwd=ROOT, text=True, input=json.dumps(data) if data is not None else None,
                             capture_output=True, timeout=10)
        self.assertEqual(run.returncode, expected, run.stderr)
        return json.loads(run.stdout) if expected == 0 else run.stderr

    def test_demo_joins_all_four_apps(self):
        self.assertEqual([row["imported"] for row in self.demo["imported"]], [2, 4, 1])
        self.assertEqual(self.demo["debits_cents"], 543732)
        self.assertEqual(self.demo["debits_cents"], self.demo["credits_cents"])
        self.assertEqual(self.call("gestix", "stock")[0]["quantity_thousandths"], 6000)
        self.assertEqual([row["accumulated_cents"] for row in self.call("imobix", "register")], [9000, 3000])
        payslip, = self.call("salix", "payslips", "--period", "2025-01")
        self.assertEqual(payslip["net_cents"], 253828)
        self.assertEqual(payslip["worked_basis_points"], 10000)
        balance = self.call("contix", "balance", "--period", "2025-01")
        self.assertEqual(next(row["opening_cents"] for row in balance if row["code"] == "cash"), 1000000)
        self.assertEqual(self.call("contix", "pending", "--period", "2025-01"), [])
        self.assertEqual(self.call("contix", "import", "--period", "2025-01", data={"origin": "Gestix"})["imported"], 0)

    def test_stock_document_is_atomic_and_visible_after_import(self):
        sale = {"reference": "S-002", "day": "2025-02-01", "direction": "out", "warehouse": "Main", "partner": "Example",
                "accounts": {"party": "ar", "sales": "sales", "inventory": "stock", "cost": "cost"},
                "lines": [{"item": "PAPER", "quantity": "1.5", "net": "30.00"},
                          {"item": "MISSING", "quantity": "1", "net": "12.00"}]}
        error = self.call("gestix", "movement", data=sale, expected=2)
        self.assertIn("Insufficient stock", error)
        self.assertEqual(self.call("gestix", "stock"), self.demo["stock"])
        sale["lines"].pop()
        note = self.call("gestix", "movement", data=sale)["accounting_note"]
        self.assertEqual(self.call("gestix", "stock")[0]["quantity_thousandths"], 4500)
        self.assertEqual(self.call("contix", "journal", "--period", "2025-02"), [])
        self.assertEqual(self.call("contix", "pending", "--period", "2025-02")[0]["id"], note)
        self.call("contix", "import", "--period", "2025-02", data={"origin": "Gestix"})
        self.assertEqual([row["cents"] for row in self.call("contix", "journal", "--period", "2025-02")], [3000, 1500])
        self.call("gestix", "movement", data=sale, expected=2)
        self.assertEqual(self.call("gestix", "stock")[0]["quantity_thousandths"], 4500)

    def test_depreciation_period_order_and_disposal(self):
        asset = {"id": "TEST", "kind": "fixed", "name": "Rounding fixture", "day": "2025-02-01",
                 "starts": "2025-02", "cost": "0.10", "life_months": 3, "accounts": {"asset": "asset", "payable": "apy"}}
        accounts = {"fixed": {"expense": "dep", "accumulated": "accdep"},
                    "inventory": {"expense": "wear", "accumulated": "accwear"}}
        self.call("imobix", "acquire", data=asset)
        self.call("imobix", "depreciation", "--period", "2025-03", data={"accounts": accounts}, expected=2)
        amounts = []
        for period in ["2025-02", "2025-03", "2025-04"]:
            rows = self.call("imobix", "depreciation", "--period", period, data={"accounts": accounts})
            amounts.append(next(row["cents"] for row in rows if row["asset"] == "TEST"))
            self.assertEqual(self.call("imobix", "depreciation", "--period", period, data={"accounts": accounts}), [])
        self.assertEqual(amounts, [3, 4, 3])
        self.call("imobix", "dispose", data={"id": "TEST", "day": "2025-05-10"})
        self.assertEqual(next(row for row in self.call("imobix", "register") if row["id"] == "TEST")["remaining_cents"], 0)

    def test_gestix_partial_settlement(self):
        result = self.call("gestix", "settle", data={"reference": "PAY-1", "document": "S-001", "day": "2025-01-11",
                           "amount": "25.00", "bank_account": "cash"})
        self.assertEqual(result["outstanding_cents"], 6460)
        balance, = self.call("gestix", "balances", data={"partner": "Customer A"})
        self.assertEqual(balance["paid_cents"], 2500)
        self.call("gestix", "settle", data={"reference": "PAY-2", "document": "S-001", "day": "2025-01-12",
                  "amount": "65.00", "bank_account": "cash"}, expected=2)
        self.assertEqual(self.call("contix", "import", "--period", "2025-01", data={"origin": "Gestix"})["imported"], 1)
        journal = self.call("contix", "journal", "--period", "2025-01")
        entry = next(row for row in journal if row["id"] == result["accounting_note"])
        self.assertEqual((entry["debit"], entry["credit"], entry["cents"]), ("cash", "ar", 2500))

    def test_lock_and_unrelated_database(self):
        self.call("contix", "lock", "--period", "2025-02")
        error = self.call("contix", "import", "--period", "2025-02", data={"origin": "Gestix"}, expected=2)
        self.assertIn("locked", error)
        self.db = Path(self.directory.name) / "other.sqlite3"
        with closing(sqlite3.connect(self.db)) as connection, connection:
            connection.execute("CREATE TABLE unrelated (data TEXT)")
        self.assertIn("Choose a new database", self.call("gestix", "stock", expected=2))
        with closing(sqlite3.connect(self.db)) as connection:
            self.assertEqual(connection.execute("SELECT name FROM sqlite_schema").fetchall(), [("unrelated",)])


if __name__ == "__main__":
    unittest.main()
