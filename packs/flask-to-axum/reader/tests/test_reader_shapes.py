"""The reader on small apps written inside each test: shapes that are rare, and input that is broken.

    python -m unittest discover -s packs/flask-to-axum/reader/tests
"""

import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import flask_reader  # noqa: E402
import verify_routes  # noqa: E402

HEAD = "from flask import Flask, Blueprint, render_template, abort, jsonify\n"


def read(files: dict) -> tuple[dict, dict]:
    """The inventory of an app made of these files (text or bytes), and its units by id."""
    with tempfile.TemporaryDirectory() as folder:
        for name, content in files.items():
            path = Path(folder) / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(content if isinstance(content, bytes) else content.encode("utf-8"))
        inventory = flask_reader.inventory(Path(folder), None, "source")
    return inventory, {unit["id"]: unit for unit in inventory["units"]}


class NestedAndGuardedTests(unittest.TestCase):
    FACTORY = HEAD + (
        "def create_app():\n"
        "    app = Flask(__name__)\n"
        "    @app.errorhandler(404)\n"
        "    def missing(e):\n"
        "        return render_template('404.html'), 404\n"
        "    @app.before_request\n"
        "    def stamp():\n"
        "        pass\n"
        "    if app.debug:\n"
        "        @app.route('/debug')\n"
        "        def debug():\n"
        "            return 'd'\n"
        "    def helper():\n"
        "        return 1\n"
        "    return app\n"
        "try:\n"
        "    import fast\n"
        "    def fallback():\n"
        "        return 1\n"
        "except ImportError:\n"
        "    def fallback_too():\n"
        "        return 2\n"
        "if True:\n"
        "    class Late:\n"
        "        def work(self):\n"
        "            return 1\n")

    def test_a_hook_inside_the_factory_is_a_hook(self):
        _, units = read({"app.py": self.FACTORY})
        self.assertEqual({"when": "errorhandler", "handles": 404, "renders": ["404.html"]}, units["app.hook.missing"]["facts"])
        self.assertEqual("before_request", units["app.hook.stamp"]["facts"]["when"])

    def test_a_route_under_an_if_inside_the_factory_is_a_route(self):
        _, units = read({"app.py": self.FACTORY})
        self.assertEqual("/debug", units["app.route.debug"]["facts"]["path"])

    def test_a_function_under_a_try_is_a_function(self):
        _, units = read({"app.py": self.FACTORY})
        self.assertEqual(19, units["app.function.fallback"]["line"])
        self.assertIn("app.function.fallback_too", units)
        self.assertIn("app.function.Late.work", units)

    def test_a_plain_function_inside_another_is_part_of_it(self):
        _, units = read({"app.py": self.FACTORY})
        self.assertNotIn("app.function.helper", units)

    def test_a_class_inside_a_function_is_no_unit_and_is_named(self):
        inventory, units = read({"app.py": "def make():\n    class Inner:\n        def work(self):\n            return 1\n    return Inner\n"})
        self.assertEqual(["app.function.make"], sorted(units))
        self.assertTrue([warning for warning in inventory["warnings"] if "app.py:2" in warning and "Inner" in warning])


class RouteShapeTests(unittest.TestCase):
    def test_a_method_shortcut_is_a_route(self):
        _, units = read({"app.py": HEAD + "app = Flask(__name__)\n@app.get('/short')\ndef short():\n    return 'x'\n",
                         "api.py": HEAD + "bp = Blueprint('api', __name__, url_prefix='/api')\n@bp.post('/send')\ndef send():\n    return 'x'\n"
                         "@bp.route('/both', methods=['PUT'])\n@bp.delete('/gone')\ndef both():\n    return 'x'\n"})
        self.assertEqual(("/short", ["GET"]), (units["app.route.short"]["facts"]["path"], units["app.route.short"]["facts"]["methods"]))
        self.assertEqual(("/api/send", ["POST"], "api.send"), tuple(units["api.route.send"]["facts"][key] for key in ("path", "methods", "endpoint")))
        self.assertEqual([{"path": "/api/gone", "endpoint": "api.both", "methods": ["DELETE"]}], units["api.route.both"]["facts"]["also_at"])

    def test_a_function_given_to_add_url_rule_is_a_route(self):
        _, units = read({"app.py": HEAD + "def create_app():\n    app = Flask(__name__)\n    def plain():\n        return render_template('plain.html')\n"
                         "    app.add_url_rule('/plain', view_func=plain, methods=['GET', 'POST'])\n    app.add_url_rule('/hello', 'hi', hello)\n"
                         "    app.add_url_rule('/hello2', 'hi2', hello)\n    return app\ndef hello():\n    return 'hi'\n"})
        self.assertEqual({"path": "/plain", "methods": ["GET", "POST"], "endpoint": "plain", "guards": [], "renders": ["plain.html"]},
                         units["app.route.plain"]["facts"])
        self.assertEqual(("/hello", ["GET"], "hi"), tuple(units["app.route.hello"]["facts"][key] for key in ("path", "methods", "endpoint")))
        self.assertEqual([{"path": "/hello2", "endpoint": "hi2"}], units["app.route.hello"]["facts"]["also_at"])
        self.assertNotIn("app.function.hello", units)

    def test_a_view_class_that_is_registered_is_a_route_with_its_methods(self):
        inventory, units = read({"app.py": HEAD + "from flask.views import MethodView\napp = Flask(__name__)\n"
                                 "class Items(MethodView):\n    def get(self):\n        return render_template('items.html')\n"
                                 "    def post(self):\n        abort(403)\n    def total(self):\n        return 1\n"
                                 "app.add_url_rule('/items', view_func=Items.as_view('items'))\n",
                                 "templates/items.html": "x"})
        items = units["app.route.Items"]
        self.assertEqual(("/items", ["GET", "POST"], "items", "class"), tuple(items["facts"][key] for key in ("path", "methods", "endpoint", "view")))
        self.assertEqual(["items.html"], items["facts"]["renders"])
        self.assertEqual(["app.template.items"], items["uses"])
        self.assertNotIn("app.function.Items.get", units)
        self.assertEqual({"of": "app.route.Items", "class": "Items"}, units["app.function.Items.total"]["facts"])
        self.assertEqual([], inventory["warnings"])

    VIEW = (HEAD + "from flask.views import MethodView\nfrom flask_login import login_required\napp = Flask(__name__)\n"
            "class Items(MethodView):\n    decorators = [login_required, cached]\n    def get(self):\n        return 'g'\n    def post(self):\n        return 'p'\n"
            "view = Items.as_view('items')\n"
            "app.add_url_rule('/items', view_func=Items.as_view('items'), methods=['GET'])\n"
            "app.add_url_rule('/items/new', view_func=Items.as_view('new_item'), methods=['POST'])\n"
            "app.add_url_rule('/items/all', view_func=Items.as_view('all_items'))\n"
            "app.add_url_rule('/items/some', view_func=Items.as_view('some_items'), methods=SOME)\n"
            "login.login_view = 'items'\n")

    def test_a_rule_that_narrows_a_view_classes_methods_is_believed(self):
        _, units = read({"app.py": self.VIEW})
        facts = units["app.route.Items"]["facts"]
        self.assertEqual(("/items", ["GET"]), (facts["path"], facts["methods"]))
        self.assertEqual([{"path": "/items/new", "methods": ["POST"], "endpoint": "new_item"},
                          {"path": "/items/all", "methods": ["GET", "POST"], "endpoint": "all_items"},
                          {"path": "/items/some", "methods": [], "methods_written": "SOME", "endpoint": "some_items", "unread": ["methods"]}], facts["also_at"])

    def test_a_view_classes_decorators_are_named_and_a_declared_guard_among_them_counts(self):
        inventory, units = read({"app.py": self.VIEW})
        self.assertEqual(["login_required", "cached"], units["app.route.Items"]["facts"]["guards"])
        self.assertIn("app.setup.app", units["app.route.Items"]["uses"])
        self.assertTrue([warning for warning in inventory["warnings"] if warning.startswith("app.py:5:") and "login_required, cached" in warning])

    def test_a_view_class_that_no_rule_names_says_its_address_is_not_read(self):
        inventory, units = read({"app.py": "from flask.views import MethodView\nclass Items(MethodView):\n    def get(self):\n        return 'g'\n"})
        self.assertEqual({"methods": ["GET"], "view": "class", "unread": ["path"], "handlers": [{"name": "get", "line": 3}]}, units["app.route.Items"]["facts"])
        self.assertTrue([warning for warning in inventory["warnings"] if "Items" in warning and "address" in warning])

    def test_two_blueprints_in_one_file_each_get_their_routes(self):
        _, units = read({"views.py": HEAD + "one = Blueprint('one', __name__, url_prefix='/one')\ntwo = Blueprint('two', __name__, url_prefix='/two')\n"
                         "@one.route('/a')\ndef a():\n    return 'a'\n@two.route('/b')\ndef b():\n    return 'b'\n"
                         "@two.before_request\ndef check():\n    pass\ndef helper():\n    pass\n"})
        self.assertEqual(("one", "/one/a"), (units["one.route.a"]["namespace"], units["one.route.a"]["facts"]["path"]))
        self.assertEqual(("two", "/two/b"), (units["two.route.b"]["namespace"], units["two.route.b"]["facts"]["path"]))
        self.assertIn("two.hook.check", units)
        self.assertIn("one.function.helper", units)   # no blueprint of its own: the file's first


class UnreadTests(unittest.TestCase):
    APP = HEAD + ("app = Flask(__name__)\nPREFIX = '/api'\nMETHODS = ['POST']\n"
                  "@app.route(PREFIX + '/x', methods=METHODS)\ndef x():\n    return 'x'\n"
                  "@app.route(rule='/y')\ndef y():\n    return 'y'\n"
                  "@app.route('/z', methods=METHODS)\ndef z():\n    return 'z'\n")

    def test_an_address_that_is_no_literal_is_said_and_not_guessed(self):
        inventory, units = read({"app.py": self.APP})
        self.assertEqual({"path": "PREFIX + '/x'", "methods": [], "methods_written": "METHODS", "endpoint": "x", "guards": [], "unread": ["path", "methods"]},
                         units["app.route.x"]["facts"])
        self.assertTrue([warning for warning in inventory["warnings"] if warning.startswith("app.py:5:") and "PREFIX + '/x'" in warning])

    def test_methods_that_are_no_literal_are_not_read_as_get(self):
        _, units = read({"app.py": self.APP})
        self.assertEqual(("/z", [], ["methods"]), tuple(units["app.route.z"]["facts"][key] for key in ("path", "methods", "unread")))

    def test_an_address_given_by_its_name_is_read(self):
        _, units = read({"app.py": self.APP})
        self.assertEqual("/y", units["app.route.y"]["facts"]["path"])
        self.assertNotIn("unread", units["app.route.y"]["facts"])

    def test_the_route_comparison_leaves_out_what_was_not_read(self):
        inventory, _ = read({"app.py": self.APP})
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "inventory.json"
            path.write_text(json.dumps(inventory), encoding="utf-8")
            self.assertEqual({("/y", "GET")}, verify_routes.inventory_routes(str(path)))
            self.assertEqual(["app.route.x", "app.route.z"], verify_routes.unread_routes(str(path)))

    def test_the_route_comparison_says_what_the_running_app_has_for_a_route_it_leaves_out(self):
        inventory, _ = read({"app.py": self.APP})
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "inventory.json"
            path.write_text(json.dumps(inventory), encoding="utf-8")
            said = verify_routes.left_out(str(path), [("x", "/api/x", {"POST", "OPTIONS"}), ("z", "/z", {"POST"}), ("y", "/y", {"GET", "HEAD"})])
        self.assertEqual(["app.route.x is not compared: the reader could not read its address or its methods. The app serves POST /api/x for the endpoint x.",
                          "app.route.z is not compared: the reader could not read its address or its methods. The app serves POST /z for the endpoint z."], said)
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "inventory.json"
            path.write_text(json.dumps(inventory), encoding="utf-8")
            self.assertTrue(verify_routes.left_out(str(path), [])[0].endswith("The app serves nothing for the endpoint x."))

    def test_a_blueprints_prefix_that_is_no_literal_makes_its_addresses_unread(self):
        inventory, units = read({"app.py": HEAD + "P = '/v1'\nbp = Blueprint('api', __name__, url_prefix=P)\n@bp.route('/a')\ndef a():\n    return 'a'\n"})
        self.assertEqual(("P + '/a'", ["path"]), (units["api.route.a"]["facts"]["path"], units["api.route.a"]["facts"]["unread"]))
        self.assertEqual(1, len(inventory["warnings"]))


class BrokenInputTests(unittest.TestCase):
    def test_a_file_that_is_not_utf8_is_read_and_named(self):
        inventory, units = read({"app.py": (HEAD + "app = Flask(__name__)\n# caf\xe9\n@app.route('/')\ndef index():\n    return 'x'\n").encode("latin-1")})
        self.assertIn("app.route.index", units)
        self.assertTrue([warning for warning in inventory["warnings"] if warning.startswith("app.py:") and "UTF-8" in warning])

    def test_a_python_file_with_a_mark_at_its_start_is_read(self):
        inventory, units = read({"app.py": b"\xef\xbb\xbf" + (HEAD + "app = Flask(__name__)\n@app.route('/')\ndef index():\n    return 'x'\n").encode("utf-8")})
        self.assertIn("app.route.index", units)
        self.assertEqual([], inventory["warnings"])

    def test_a_python_file_that_is_no_python_is_named_and_the_rest_is_read(self):
        inventory, units = read({"bad.py": "def (:\n", "good.py": "def fine():\n    pass\n"})
        self.assertEqual(["good.function.fine"], sorted(units))
        self.assertTrue([warning for warning in inventory["warnings"] if warning.startswith("bad.py:")])

    def test_a_file_under_templates_that_is_no_text_is_a_unit_that_says_so(self):
        inventory, units = read({"app.py": "def f():\n    pass\n", "templates/logo.png": b"\x89PNG\xff\xfe\x00\x00", "templates/a.html": "<p>x</p>"})
        self.assertEqual({"name": "logo.png", "unread": ["text"]}, units["app.template.logo_png"]["facts"])
        self.assertIn("app.template.a", units)
        self.assertTrue([warning for warning in inventory["warnings"] if warning.startswith("templates/logo.png:")])

    def test_a_template_with_a_mark_at_its_start_is_read(self):
        _, units = read({"templates/a.html": b"\xef\xbb\xbf{% extends 'b.html' %}", "templates/b.html": "x"})
        self.assertEqual("b.html", units["app.template.a"]["facts"]["extends"])


class SkipTests(unittest.TestCase):
    FILES = {
        "pkg/__init__.py": "def make():\n    pass\n",
        "pkg/ab_test.py": "def variant():\n    pass\n",
        "pkg/build/routes.py": HEAD + "bp = Blueprint('build', __name__)\n@bp.route('/build')\ndef build():\n    return 'b'\n",
        "pkg/dist/__init__.py": "def ship():\n    pass\n",
        "pkg/services/mail.py": "def deliver():\n    pass\n",
        "pkg/utils/__init__.py": "def util_init():\n    pass\n",
        "pkg/utils/mail.py": "def send():\n    pass\n",
        "pkg/deep/more/tests/helpers.py": "def helper():\n    pass\n",
        "tests/test_app.py": "def test_it():\n    pass\n",
        "pkg/tests/test_more.py": "def test_more():\n    pass\n",
        "test_root.py": "def test_root():\n    pass\n",
        "conftest.py": "def fixture():\n    pass\n",
        "build/lib/pkg/copy.py": "def copy():\n    pass\n",
        ".venv/lib/site.py": "def site():\n    pass\n",
    }

    def test_a_package_named_as_a_build_folder_and_a_file_that_ends_in_test_are_read(self):
        _, units = read(self.FILES)
        self.assertIn("build.route.build", units)
        self.assertIn("ab_test.function.variant", units)
        self.assertIn("dist.function.ship", units)
        self.assertIn("helpers.function.helper", units)

    def test_tests_and_build_folders_at_their_usual_places_are_skipped_and_every_file_is_named(self):
        inventory, units = read(self.FILES)
        self.assertFalse([unit["id"] for unit in units.values() if unit["name"] in ("test_it", "test_more", "test_root", "fixture", "copy", "site")])
        skipped = sorted(warning.split(":")[0] for warning in inventory["warnings"] if "skipped" in warning)
        self.assertEqual([".venv", "build/lib/pkg/copy.py", "conftest.py", "pkg/tests/test_more.py", "test_root.py", "tests/test_app.py"], skipped)

    def test_two_files_of_one_name_in_two_packages_are_two_modules(self):
        _, units = read(self.FILES)
        self.assertEqual("services_mail", units["services_mail.function.deliver"]["namespace"])
        self.assertEqual("utils_mail", units["utils_mail.function.send"]["namespace"])

    def test_only_the_first_package_is_the_app(self):
        _, units = read(self.FILES)
        self.assertEqual("pkg/__init__.py", units["app.function.make"]["file"])
        self.assertEqual("pkg/utils/__init__.py", units["utils.function.util_init"]["file"])


class EdgeTests(unittest.TestCase):
    FILES = {
        "app.py": HEAD + ("app = Flask(__name__)\n"
                          "@app.route('/', methods=['GET', 'POST'])\ndef index():\n    return render_template('index.html')\n"
                          "@app.route('/list')\ndef listing():\n    return render_template('index.html')\n"
                          "@app.route('/translate', methods=['POST'])\ndef translate():\n    return {}\n"
                          "@app.route('/twice')\ndef twice():\n    return ''\n"
                          "@app.route('/twice', methods=['POST'])\ndef twice_post():\n    return ''\n"
                          "@app.route('/item/<int:id>')\ndef item(id):\n    return ''\n"),
        "templates/index.html": ("<link href=\"{{ url_for('static', filename='css/site.css') }}\">\n"
                                 "<form method=\"post\"><input name=\"q\"></form>\n"
                                 "<form method=\"get\"><input name=\"f\"></form>\n"
                                 "<script>fetch('/translate'); fetch('/twice'); fetch('/nowhere'); go('/item/3');</script>\n"),
        "templates/other.html": "<script>parts = path.split('/'); go('/item/' + name);</script>\n",
        "templates/home.html": "<a href=\"/\">Home</a>\n",
        "static/css/site.css": "p {}",
        "static/app.js": "fetch('/translate'); fetch('/twice'); x.split('/');\n",
        "static/lib.min.js": "fetch('/translate');\n",
        "static/logo.png": b"\x89PNG\x00\xff",
    }

    def test_a_slash_alone_is_an_address_only_as_a_links_value(self):
        _, units = read(self.FILES)
        self.assertEqual([], units["app.template.other"]["uses"])
        self.assertNotIn("by_address", units["app.template.other"]["facts"])
        self.assertEqual((["/"], ["app.route.index"]), (units["app.template.home"]["facts"]["by_address"], units["app.template.home"]["uses"]))

    def test_a_script_under_static_is_read_for_addresses_too(self):
        inventory, units = read(self.FILES)
        script = units["app.static.app.js"]
        self.assertEqual({"name": "app.js", "by_address": ["/translate"], "by_address_unclear": ["/twice"]}, script["facts"])
        self.assertEqual(["app.route.translate"], script["uses"])

    def test_a_packed_script_and_a_file_that_is_no_script_are_not_read_for_addresses(self):
        inventory, units = read(self.FILES)
        self.assertEqual(({"name": "lib.min.js"}, []), (units["app.static.lib.min.js"]["facts"], units["app.static.lib.min.js"]["uses"]))
        self.assertEqual({"name": "logo.png"}, units["app.static.logo.png"]["facts"])
        self.assertEqual([], inventory["warnings"])

    def test_a_template_uses_the_static_file_it_links_to(self):
        _, units = read(self.FILES)
        self.assertIn("app.static.css.site.css", units["app.template.index"]["uses"])

    def test_a_form_that_posts_to_its_own_page_uses_the_route_that_renders_it_and_takes_post(self):
        _, units = read(self.FILES)
        self.assertEqual(["app.route.index"], units["app.form.index.1"]["facts"]["posts_to"])
        self.assertEqual(["app.route.index", "app.template.index"], units["app.form.index.1"]["uses"])
        self.assertNotIn("posts_to", units["app.form.index.2"]["facts"])
        self.assertEqual(["app.template.index"], units["app.form.index.2"]["uses"])

    def test_an_address_written_as_text_gives_an_edge_when_it_is_one_routes_and_says_so(self):
        _, units = read(self.FILES)
        index = units["app.template.index"]
        self.assertEqual(["/translate"], index["facts"]["by_address"])
        self.assertEqual(["/twice"], index["facts"]["by_address_unclear"])
        self.assertIn("app.route.translate", index["uses"])
        self.assertFalse({"app.route.twice", "app.route.twice_post", "app.route.item"} & set(index["uses"]))


class HookAndTextTests(unittest.TestCase):
    APP = HEAD + ("from flask_babel import _\napp = Flask(__name__)\n"
                  "@app.context_processor\ndef inject():\n    return {}\n"
                  "@app.template_filter('nice')\ndef nice_filter(value):\n    return value\n"
                  "@login.unauthorized_handler\ndef refuse():\n    return jsonify(error='Sign in first.'), 401\n"
                  "@app.route('/a/<int:id>')\ndef a(id):\n    item = db.get_or_404(Item, id)\n    other = db.first_or_404(query)\n    abort(code=410)\n"
                  "@app.route('/b')\ndef b():\n    send(subject=_('Your order'))\n    flash(_('Sent.'))\n    abort(400, 'No such thing.')\n"
                  "    return jsonify({'error': 'Too late.'})\n")

    def test_what_a_decorator_hands_to_the_framework_is_a_hook(self):
        _, units = read({"app.py": self.APP})
        self.assertEqual({"when": "context_processor"}, units["app.hook.inject"]["facts"])
        self.assertEqual({"when": "template_filter", "name": "nice"}, units["app.hook.nice_filter"]["facts"])
        self.assertEqual("unauthorized_handler", units["app.hook.refuse"]["facts"]["when"])

    def test_a_lookup_that_answers_404_is_an_abort(self):
        _, units = read({"app.py": self.APP})
        self.assertEqual([404, 404, 410], sorted(units["app.route.a"]["facts"]["aborts"]))

    def test_a_text_that_is_shown_and_not_flashed_is_a_text(self):
        _, units = read({"app.py": self.APP})
        self.assertEqual(["Sent."], units["app.route.b"]["facts"]["messages"])
        self.assertEqual(["No such thing.", "Too late.", "Your order"], units["app.route.b"]["facts"]["texts"])
        self.assertEqual(["Sign in first."], units["app.hook.refuse"]["facts"]["texts"])


class ClassTests(unittest.TestCase):
    MODELS = ("class Base(db.Model):\n    __abstract__ = True\n    id = db.Column(db.Integer, primary_key=True)\n    def touch(self):\n        pass\n"
              "class Cart(Base):\n    total = db.Column(db.Integer)\n"
              "    @classmethod\n    def newest(cls):\n        return cls.pick()\n"
              "    @property\n    def empty(self):\n        return self.count() == 0\n"
              "    def count(self):\n        return 0\n"
              "    @staticmethod\n    def pick():\n        return None\n"
              "class Shelf(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    def count(self):\n        return 1\n"
              "    def pick(self):\n        return 2\n")

    def test_an_abstract_model_is_no_table_and_a_class_made_from_it_is_one(self):
        _, units = read({"models.py": self.MODELS})
        self.assertEqual(["table.cart", "table.shelf"], sorted(unit_id for unit_id in units if unit_id.startswith("table.")))
        self.assertEqual({"of": "models.class.Base", "class": "Base"}, units["models.function.Base.touch"]["facts"])
        self.assertEqual({"abstract": True, "columns": [{"name": "id", "type": "Integer", "nullable": False, "key": True}]}, units["models.class.Base"]["facts"])

    def test_a_class_method_and_a_property_say_so(self):
        _, units = read({"models.py": self.MODELS})
        self.assertTrue(units["models.function.Cart.newest"]["facts"]["classmethod"])
        self.assertTrue(units["models.function.Cart.empty"]["facts"]["property"])
        self.assertNotIn("static", units["models.function.Cart.newest"]["facts"])

    def test_a_call_on_the_own_object_is_traced_though_two_classes_have_the_name(self):
        _, units = read({"models.py": self.MODELS})
        self.assertEqual(["models.function.Cart.count", "table.cart"], units["models.function.Cart.empty"]["uses"])
        self.assertEqual(["models.function.Cart.pick", "table.cart"], units["models.function.Cart.newest"]["uses"])
        self.assertNotIn("by_name_unclear", units["models.function.Cart.empty"]["facts"])

    def test_a_form_names_the_methods_the_language_calls_and_the_form_it_is_made_from(self):
        _, units = read({"forms.py": "from flask_wtf import FlaskForm\nfrom wtforms import StringField\n"
                         "class Named(FlaskForm):\n    name = StringField('Name')\n    def __init__(self, original, *args, **kwargs):\n        super().__init__(*args, **kwargs)\n"
                         "    def validate_name(self, name):\n        pass\n"
                         "class Renamed(Named):\n    pass\n"})
        self.assertEqual([{"name": "__init__", "line": 5}], units["forms.form.Named"]["facts"]["methods"])
        self.assertEqual(["validate_name"], units["forms.form.Named"]["facts"]["validate_methods"])
        self.assertEqual(["forms.form.Named"], units["forms.form.Renamed"]["facts"]["inherits"])
        self.assertEqual(["forms.form.Named"], units["forms.form.Renamed"]["uses"])
        self.assertNotIn("inherits", units["forms.form.Named"]["facts"])


if __name__ == "__main__":
    unittest.main()
