from calendar import monthrange
from contextlib import contextmanager
from datetime import date
from decimal import Decimal, InvalidOperation
from pathlib import Path
import sqlite3


APPLICATION_ID = 0x47524658


def open_workspace(path):
    db = sqlite3.connect(path, isolation_level=None)
    db.row_factory = sqlite3.Row
    try:
        db.execute("PRAGMA foreign_keys = ON")
        application_id, has_schema = db.execute(
            "SELECT application_id, EXISTS (SELECT 1 FROM sqlite_schema) FROM pragma_application_id"
        ).fetchone()
        if application_id == APPLICATION_ID:
            return db
        if application_id or has_schema:
            raise ValueError("Choose a new database or an existing Grafix reference database.")
        schema = Path(__file__).with_name("schema.sql").read_text(encoding="utf-8")
        db.executescript(f"BEGIN IMMEDIATE;\n{schema}\nPRAGMA application_id = {APPLICATION_ID};\nCOMMIT;")
        return db
    except BaseException:
        db.close()
        raise


@contextmanager
def transaction(db):
    db.execute("BEGIN IMMEDIATE")
    try:
        yield
        db.commit()
    except BaseException:
        db.rollback()
        raise


def records(db, statement, parameters=()):
    return [dict(row) for row in db.execute(statement, parameters)]


def label(value):
    if not isinstance(value, str) or not value.strip():
        raise ValueError("Expected a nonempty text value.")
    return value.strip()


def optional_label(value):
    return None if value is None else label(value)


def calendar_day(value):
    value = label(value)
    if date.fromisoformat(value).isoformat() != value:
        raise ValueError("Use YYYY-MM-DD for dates.")
    return value


def month(value):
    value = label(value)
    calendar_day(value + "-01")
    return value


def month_number(value):
    day = date.fromisoformat(month(value) + "-01")
    return 12 * day.year + day.month


def month_end(value):
    first = date.fromisoformat(month(value) + "-01")
    return first.replace(day=monthrange(first.year, first.month)[1]).isoformat()


def scaled(value, factor, minimum=0):
    if isinstance(value, bool) or not isinstance(value, (Decimal, int, str)):
        raise ValueError("Provide a decimal string or JSON number.")
    try:
        number = Decimal(value)
    except InvalidOperation as error:
        raise ValueError(f"Invalid decimal value {value!r}.") from error
    # The bound leaves room for arithmetic in SQLite INTEGER columns.
    if not number.is_finite() or not 0 <= number <= Decimal(10**12) / factor:
        raise ValueError("Decimal value is outside the supported range.")
    if number and number < Decimal(1) / factor:
        raise ValueError(f"Use exact units of 1/{factor}.")
    numerator, denominator = number.as_integer_ratio()
    whole, remainder = divmod(numerator * factor, denominator)
    if remainder or whole < minimum:
        raise ValueError(f"Use exact units of 1/{factor}, with a minimum of {minimum}/{factor}.")
    return whole


def require_open(db, period):
    if db.execute("SELECT 1 FROM locked_period WHERE period = ?", (month(period),)).fetchone():
        raise ValueError(f"The Contix period {period} is locked.")


def rounded_ratio(numerator, denominator):
    """Round a nonnegative ratio to the nearest integer, with halves rounded up."""
    return (2 * numerator + denominator) // (2 * denominator)


def entries(value):
    if not isinstance(value, list) or not value or any(not isinstance(item, dict) for item in value):
        raise ValueError("Expected a nonempty list of objects.")
    return value
