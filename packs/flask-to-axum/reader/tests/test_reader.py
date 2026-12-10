"""The reader on a small Flask app written for it (tests/app). Standard library only:

    python -m unittest discover -s packs/flask-to-axum/reader/tests
"""

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import flask_reader  # noqa: E402
from test_reader_shapes import HEAD, read  # noqa: E402

APP = Path(__file__).resolve().parent / "app"


class ReaderTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.inventory = flask_reader.inventory(APP, "abc123")
        cls.units = {unit["id"]: unit for unit in cls.inventory["units"]}

    def test_the_inventory_says_what_was_read(self):
        self.assertEqual(2, self.inventory["format"])
        self.assertFalse([unit["id"] for unit in self.inventory["units"] if "module" in unit])
        self.assertEqual({"root": APP.as_posix(), "commit": "abc123", "language": "python", "framework": "flask"}, self.inventory["source"])

    def test_the_root_is_kept_as_it_was_given_not_as_this_machines_path(self):
        self.assertEqual("source", flask_reader.inventory(APP, None, "source")["source"]["root"])

    def test_every_unit_has_an_id_a_kind_a_module_a_file_and_a_line(self):
        for unit in self.units.values():
            self.assertTrue(unit["kind"] and unit["namespace"] and unit["name"], unit["id"])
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
        self.assertEqual("db", purchase["namespace"])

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

    def test_a_unit_says_which_of_its_uses_only_name_an_address(self):
        # A link, a redirect and a form's target name a route's address and run none of its code.
        self.assertEqual(["orders.route.index"], self.units["app.template.base"]["addresses"])
        self.assertEqual(["orders.route.index"], self.units["orders.route.cancel"]["addresses"])
        self.assertEqual(["orders.route.cancel"], self.units["orders.form.index.2"]["addresses"])
        self.assertEqual(["orders.route.cancel"], self.units["orders.template.index"]["addresses"])
        # A template that is rendered or extended, a function that is called and a table are code and data.
        self.assertEqual([], self.units["orders.route.index"]["addresses"])
        self.assertEqual([], self.units["orders.function.find_order"]["addresses"])
        for unit in self.units.values():
            self.assertLessEqual(set(unit["addresses"]), set(unit["uses"]), unit["id"])

    def test_a_static_file_is_a_unit(self):
        self.assertEqual("static", self.units["app.static.site.css"]["kind"])

    def test_a_route_says_at_which_addresses_it_answers(self):
        # Its own address and every second one, as the old app's route writes them.
        self.assertEqual(["/orders/", "/"], self.units["orders.route.index"]["at"])
        self.assertEqual(["/orders/<int:id>/cancel"], self.units["orders.route.cancel"]["at"])
        self.assertEqual(["/ping"], self.units["app.route.ping"]["at"])

    def test_a_static_file_answers_at_the_static_route_and_at_its_own_address(self):
        self.assertEqual(["/static/<path:filename>", "/static/site.css"], self.units["app.static.site.css"]["at"])
        _, units = read({"app.py": HEAD + "app = Flask(__name__)\n", "static/css/site.css": "p {}", "static/app.js": ""})
        self.assertEqual(["/static/<path:filename>", "/static/css/site.css"], units["app.static.css.site.css"]["at"])
        self.assertEqual(["/static/<path:filename>", "/static/app.js"], units["app.static.app.js"]["at"])

    def test_a_blueprints_static_file_has_no_address_and_says_so(self):
        # Flask serves a blueprint's static folder under the blueprint's prefix or its own static_url_path: the reader
        # does not know which, and does not guess. The app's own static files keep their address.
        files = {"app.py": HEAD + "app = Flask(__name__)\n", "static/site.css": "p {}",
                 "shop/__init__.py": "", "shop/static/shop.css": "p {}", "shop/assets/logo.svg": "",
                 "shop/views.py": HEAD + "bp = Blueprint('shop', __name__, url_prefix='/shop', static_folder='static')\n"
                                         "other = Blueprint('other', __name__, static_folder='assets')\n"
                                         "third = Blueprint('third', __name__, static_folder=FOLDER)\n"}
        inventory, units = read(files)
        self.assertEqual(["/static/<path:filename>", "/static/site.css"], units["app.static.site.css"]["at"])
        self.assertEqual([], units["app.static.shop.css"]["at"])
        self.assertEqual(["at"], units["app.static.shop.css"]["facts"]["unread"])
        self.assertNotIn("unread", units["app.static.site.css"]["facts"])
        self.assertIn("shop/static/shop.css: a static file of the blueprint 'shop'; its address was not read", inventory["warnings"])
        self.assertIn("shop/views.py:3: the blueprint 'other' has the static folder 'assets'; its files were not read", inventory["warnings"])
        self.assertIn("shop/views.py:4: the blueprint 'third' has the static folder FOLDER; its files were not read", inventory["warnings"])

    def test_a_unit_that_is_no_route_and_no_static_file_answers_at_no_address(self):
        for unit in self.units.values():
            if unit["kind"] not in ("route", "static"):
                self.assertEqual([], unit["at"], unit["id"])

    def test_the_addresses_a_unit_answers_at_come_after_the_addresses_it_names(self):
        for unit in self.inventory["units"]:
            keys = list(unit)
            self.assertEqual(("addresses", "at", "facts"), tuple(keys[keys.index("addresses"):]), unit["id"])

    def test_an_address_twice_is_given_once_and_in_the_order_it_was_written(self):
        _, units = read({"app.py": HEAD + ("app = Flask(__name__)\n"
                                           "@app.route('/')\n@app.route('/index')\n@app.route('/')\ndef index():\n    return 'i'\n"
                                           "app.add_url_rule('/home', endpoint='index')\n")})
        self.assertEqual(["/", "/index", "/home"], units["app.route.index"]["at"])

    def test_an_address_that_was_not_read_is_no_address_a_route_answers_at(self):
        _, units = read({"app.py": HEAD + ("app = Flask(__name__)\nPREFIX = '/api'\nMETHODS = ['POST']\n"
                                           "@app.route(PREFIX + '/x')\ndef x():\n    return 'x'\n"
                                           "@app.route('/z', methods=METHODS)\ndef z():\n    return 'z'\n"
                                           "@app.route('/w')\n@app.route(PREFIX + '/w')\ndef w():\n    return 'w'\n"),
                         "views.py": "from flask.views import MethodView\nclass Items(MethodView):\n    def get(self):\n        return 'g'\n"})
        self.assertEqual([], units["app.route.x"]["at"])
        # Methods that were not read leave the address as it is.
        self.assertEqual(["/z"], units["app.route.z"]["at"])
        self.assertEqual(["/w"], units["app.route.w"]["at"])
        self.assertEqual([], units["views.route.Items"]["at"])

    def test_the_reader_says_its_version(self):
        self.assertEqual("flask-reader 0.9", self.inventory["reader"])

    def test_the_same_source_gives_the_same_inventory(self):
        self.assertEqual(self.inventory, flask_reader.inventory(APP, "abc123"))


if __name__ == "__main__":
    unittest.main()
