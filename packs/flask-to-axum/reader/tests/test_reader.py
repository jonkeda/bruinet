"""The reader on a small Flask app written for it (tests/app). Standard library only:

    python -m unittest discover -s packs/flask-to-axum/reader/tests
"""

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import flask_reader  # noqa: E402

APP = Path(__file__).resolve().parent / "app"


class ReaderTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.inventory = flask_reader.inventory(APP, "abc123")
        cls.units = {unit["id"]: unit for unit in cls.inventory["units"]}

    def test_the_inventory_says_what_was_read(self):
        self.assertEqual(1, self.inventory["format"])
        self.assertEqual({"root": APP.as_posix(), "commit": "abc123", "language": "python", "framework": "flask"}, self.inventory["source"])

    def test_the_root_is_kept_as_it_was_given_not_as_this_machines_path(self):
        self.assertEqual("source", flask_reader.inventory(APP, None, "source")["source"]["root"])

    def test_every_unit_has_an_id_a_kind_a_module_a_file_and_a_line(self):
        for unit in self.units.values():
            self.assertTrue(unit["kind"] and unit["module"] and unit["name"], unit["id"])
            self.assertTrue((APP / unit["file"]).is_file(), unit["id"])
            self.assertGreaterEqual(unit["line"], 1, unit["id"])
            for used in unit["uses"]:
                self.assertIn(used, self.units, unit["id"])

    def test_the_tests_folder_is_not_read(self):
        self.assertFalse([unit for unit in self.units.values() if unit["file"].startswith("tests/")])

    def test_a_blueprints_route_has_its_prefix_its_methods_and_its_guards(self):
        cancel = self.units["orders.route.cancel"]
        self.assertEqual("/orders/<int:id>/cancel", cancel["facts"]["path"])
        self.assertEqual(["POST"], cancel["facts"]["methods"])
        self.assertEqual("orders.cancel", cancel["facts"]["endpoint"])
        self.assertEqual(["staff_only"], cancel["facts"]["guards"])
        self.assertEqual("shop/orders.py", cancel["file"])

    def test_a_route_without_methods_is_a_get(self):
        self.assertEqual(["GET"], self.units["orders.route.index"]["facts"]["methods"])
        self.assertEqual("/orders/", self.units["orders.route.index"]["facts"]["path"])

    def test_a_route_inside_the_factory_belongs_to_the_app(self):
        self.assertEqual("/ping", self.units["app.route.ping"]["facts"]["path"])

    def test_a_second_address_for_a_route_is_kept_with_it(self):
        self.assertEqual([{"path": "/", "endpoint": "index"}], self.units["orders.route.index"]["facts"]["also_at"])

    def test_a_route_uses_what_it_renders_calls_and_reads(self):
        self.assertEqual(["orders.template.index"], self.units["orders.route.index"]["uses"])
        self.assertEqual(
            ["db.function.get_db", "orders.function.find_order", "orders.function.staff_only", "orders.route.index", "table.purchase"],
            self.units["orders.route.cancel"]["uses"])

    def test_a_method_of_the_same_name_as_a_function_is_not_a_call_to_it(self):
        # create_app calls app.config.update(...) and app.add_url_rule(...): neither is a function of the app.
        self.assertEqual(["db.function.init_app"], self.units["app.function.create_app"]["uses"])

    def test_the_messages_a_route_can_show_are_found(self):
        self.assertEqual(["No such order.", "Order {?} cancelled."], self.units["orders.route.cancel"]["facts"]["messages"])

    def test_sql_is_read_for_its_verb_and_its_tables(self):
        self.assertEqual([{"verb": "SELECT", "tables": ["customer", "purchase"]}], self.units["orders.function.find_order"]["facts"]["sql"])
        self.assertEqual([404], self.units["orders.function.find_order"]["facts"]["aborts"])

    def test_a_hook_a_command_and_a_decorator_are_told_apart(self):
        self.assertEqual("before_app_request", self.units["orders.hook.load_user"]["facts"]["when"])
        self.assertEqual("seed", self.units["db.command.seed_command"]["facts"]["name"])
        self.assertTrue(self.units["orders.function.staff_only"]["facts"]["decorates"])

    def test_a_table_has_its_columns_and_what_it_refers_to(self):
        purchase = self.units["table.purchase"]
        self.assertEqual(["id", "customer_id", "total"], [column["name"] for column in purchase["facts"]["columns"]])
        self.assertEqual("DECIMAL(10,", purchase["facts"]["columns"][2]["type"][:11])
        self.assertEqual([{"column": "customer_id", "table": "customer"}], purchase["facts"]["references"])
        self.assertEqual(["table.customer"], purchase["uses"])
        self.assertEqual("db", purchase["module"])

    def test_a_sql_column_has_the_shape_of_every_column_and_keeps_its_words(self):
        customer, purchase = (self.units[f"table.{name}"]["facts"]["columns"] for name in ("customer", "purchase"))
        self.assertEqual({"name": "id", "type": "INTEGER", "rules": "PRIMARY KEY AUTOINCREMENT", "nullable": False, "key": True}, customer[0])
        self.assertEqual({"name": "name", "type": "TEXT", "rules": "UNIQUE NOT NULL", "nullable": False, "unique": True}, customer[1])
        self.assertEqual({"name": "customer_id", "type": "INTEGER", "rules": "NOT NULL", "nullable": False, "refers": "customer.id"}, purchase[1])
        self.assertEqual((False, 0), (purchase[2]["nullable"], purchase[2]["default"]))
        self.assertTrue(purchase[2]["rules"].endswith("NOT NULL DEFAULT 0"))

    def test_a_template_has_what_it_extends_and_links_to(self):
        index = self.units["orders.template.index"]
        self.assertEqual("base.html", index["facts"]["extends"])
        self.assertEqual(["app.template.base", "orders.route.cancel"], index["uses"])
        self.assertEqual(["title", "content"], self.units["app.template.base"]["facts"]["blocks"])

    def test_two_templates_that_differ_only_in_their_ending_are_two_units(self):
        # A mail has a text and an HTML template of one name. `.html` is left out of an id, any other ending is kept.
        self.assertEqual("orders/received.html", self.units["orders.template.received"]["facts"]["name"])
        self.assertEqual("orders/received.txt", self.units["orders.template.received_txt"]["facts"]["name"])

    def test_a_form_has_its_method_its_fields_and_their_rules(self):
        search, cancel = self.units["orders.form.index.1"], self.units["orders.form.index.2"]
        self.assertEqual("GET", search["facts"]["method"])
        self.assertEqual([{"name": "q", "type": "text", "maxlength": "20"}], search["facts"]["fields"])
        self.assertEqual("POST", cancel["facts"]["method"])
        self.assertEqual("orders.cancel", cancel["facts"]["action"])
        self.assertEqual([{"name": "reason", "type": "text", "required": True}, {"name": "token", "type": "hidden"}], cancel["facts"]["fields"])
        self.assertEqual(["onclick"], cancel["facts"]["script"])
        self.assertEqual(["orders.route.cancel", "orders.template.index"], cancel["uses"])

    def test_a_static_file_is_a_unit(self):
        self.assertEqual("static", self.units["app.static.site.css"]["kind"])

    def test_the_same_source_gives_the_same_inventory(self):
        self.assertEqual(self.inventory, flask_reader.inventory(APP, "abc123"))


if __name__ == "__main__":
    unittest.main()
