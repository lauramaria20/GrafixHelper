from argparse import ArgumentParser
from contextlib import closing
from decimal import Decimal
import json
from pathlib import Path
import sqlite3
import sys

from . import contix, demo, gestix, imobix, salix
from .common import open_workspace, transaction


ACTIONS = {
    "contix": {"accounts": contix.accounts, "entry": contix.entry, "lock": contix.lock,
               "pending": contix.pending, "import": contix.import_notes,
               "journal": contix.journal, "balance": contix.trial_balance},
    "gestix": {"movement": gestix.movement, "stock": gestix.stock, "documents": gestix.documents,
               "settle": gestix.settle, "balances": gestix.balances},
    "imobix": {"acquire": imobix.acquire, "depreciation": imobix.depreciation,
               "dispose": imobix.dispose, "register": imobix.register},
    "salix": {"employee": salix.employee, "payroll": salix.payroll, "payslips": salix.payslips},
}


def main():
    parser = ArgumentParser(description="Grafix reference workflows using a local SQLite database.")
    parser.add_argument("--db", required=True, type=Path, help="Path to a new or existing reference database")
    commands = parser.add_subparsers(dest="app", required=True)
    commands.add_parser("demo", help="Load a synthetic end-to-end scenario into a fresh database")
    for app, actions in ACTIONS.items():
        command = commands.add_parser(app)
        command.add_argument("action", choices=tuple(actions))
        command.add_argument("--input", default=None, help="Path to a JSON object, or - for standard input")
        command.add_argument("--period", help="Set period without a JSON file")

    args = parser.parse_args()
    try:
        handler = demo.run if args.app == "demo" else ACTIONS[args.app][args.action]
        source = getattr(args, "input", None)
        data = {}
        if source:
            raw = sys.stdin.buffer.read() if source == "-" else Path(source).read_bytes()
            payload = raw.decode("utf-8-sig")
            data = json.loads(payload, parse_float=Decimal)
        if not isinstance(data, dict):
            raise ValueError("Provide a JSON object as input.")
        if getattr(args, "period", None):
            if "period" in data and data["period"] != args.period:
                raise ValueError("The input and --period specify different periods.")
            data["period"] = args.period
        with closing(open_workspace(args.db)) as db:
            with transaction(db):
                result = handler(db, data)
        print(json.dumps(result, indent=2, ensure_ascii=True))
    except KeyError as error:
        parser.exit(2, f"Missing required input field {error.args[0]!r}.\n")
    except (ValueError, TypeError, sqlite3.Error, OSError) as error:
        parser.exit(2, f"{error}\n")


if __name__ == "__main__":
    main()
