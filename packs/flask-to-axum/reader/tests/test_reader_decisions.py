"""The reader on small apps written inside each test: what was decided about edges, plain classes and a file's setup.

    python -m unittest discover -s packs/flask-to-axum/reader/tests
"""

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from test_reader_shapes import HEAD, read  # noqa: E402


class ValueTests(unittest.TestCase):
    FILES = {
        "work.py": "def job():\n    pass\ndef other():\n    pass\ndef third():\n    pass\n",
        "app.py": ("from threading import Thread\nimport work\nfrom work import job, other, third\n"
                   "def start():\n    Thread(target=job).start()\n    run(work.other)\n    third()\n"
                   "def local(job):\n    other = 1\n    return job, other\n"),
    }

    def test_a_function_given_as_a_value_is_used_and_said_to_be_a_value(self):
        _, units = read(self.FILES)
        start = units["app.function.start"]
        self.assertEqual(["work.function.job", "work.function.other", "work.function.third"], start["uses"])
        self.assertEqual(["job", "work.other"], start["facts"]["as_value"])

    def test_a_parameter_or_a_local_of_the_same_name_is_not_the_function(self):
        _, units = read(self.FILES)
        self.assertEqual([], units["app.function.local"]["uses"])
        self.assertNotIn("as_value", units["app.function.local"]["facts"])


class ClassAndSetupTests(unittest.TestCase):
    FILES = {
        "config.py": ("import os\nfrom dotenv import load_dotenv\nload_dotenv('.env')\n"
                      "class Config:\n    SECRET_KEY = os.environ.get('SECRET_KEY') or 'dev'\n    PER_PAGE = 25\n    ADMINS = ['a@example.com']\n"
                      "    MAIL = os.getenv('MAIL_SERVER')\n    def __repr__(self):\n        return 'c'\n    def as_dict(self):\n        return {}\n"),
        "shop/__init__.py": (HEAD + "from flask_login import LoginManager, login_required\nfrom flask_babel import lazy_gettext as _l\nfrom config import Config\n"
                             "login = LoginManager()\nlogin.login_view = 'auth.login'\nlogin.login_message = _l('Please sign in.')\n"
                             "def create_app(config=Config):\n    app = Flask(__name__)\n    login.init_app(app)\n    return app\n"),
        "shop/auth.py": (HEAD + "from flask import current_app\nfrom flask_login import login_required\nimport flask_login\n"
                         "bp = Blueprint('auth', __name__)\n"
                         "@bp.route('/login')\ndef login():\n    return 'x'\n"
                         "@bp.route('/secret')\n@login_required\ndef secret():\n    return str(current_app.config['PER_PAGE'])\n"
                         "@bp.route('/other')\n@flask_login.login_required\ndef other():\n    return current_app.config.get('NOWHERE')\n"),
    }

    def test_a_plain_class_is_a_class_unit_with_its_values(self):
        _, units = read(self.FILES)
        config = units["config.class.Config"]
        self.assertEqual(("class", "config", "Config", 4), (config["kind"], config["namespace"], config["name"], config["line"]))
        self.assertEqual([
            {"name": "SECRET_KEY", "value": "{?}", "env": "SECRET_KEY"},
            {"name": "PER_PAGE", "value": 25},
            {"name": "ADMINS", "value": ["a@example.com"]},
            {"name": "MAIL", "value": "{?}", "env": "MAIL_SERVER"},
        ], config["facts"]["values"])
        self.assertEqual([{"name": "__repr__", "line": 9}], config["facts"]["methods"])

    def test_a_plain_classes_method_is_of_its_class_unit(self):
        _, units = read(self.FILES)
        self.assertEqual({"of": "config.class.Config", "class": "Config"}, units["config.function.Config.as_dict"]["facts"])

    def test_a_files_top_level_statements_are_one_setup_unit(self):
        _, units = read(self.FILES)
        setup = units["app.setup.shop"]
        self.assertEqual(("setup", "app", "shop", "shop/__init__.py", 5), tuple(setup[key] for key in ("kind", "namespace", "name", "file", "line")))
        self.assertEqual(["login = LoginManager()", "login.login_view = 'auth.login'", "login.login_message = _l('Please sign in.')"], setup["facts"]["sets"])
        self.assertEqual(["load_dotenv('.env')"], units["config.setup.config"]["facts"]["sets"])

    def test_a_file_with_only_imports_definitions_and_a_blueprint_has_no_setup_unit(self):
        _, units = read(self.FILES)
        self.assertFalse([unit_id for unit_id in units if unit_id.startswith("auth.setup.")])

    def test_a_unit_that_reads_what_the_setup_made_uses_the_setup(self):
        _, units = read(self.FILES)
        self.assertEqual(["app.setup.shop", "config.class.Config"], units["app.function.create_app"]["uses"])

    def test_a_route_under_a_declared_guard_uses_the_unit_that_says_where_it_sends(self):
        _, units = read(self.FILES)
        setup = units["app.setup.shop"]
        self.assertEqual((["auth.login"], ["Please sign in."]), (setup["facts"]["links"], setup["facts"]["messages"]))
        self.assertEqual(["auth.route.login"], setup["uses"])
        self.assertIn("app.setup.shop", units["auth.route.secret"]["uses"])
        self.assertIn("app.setup.shop", units["auth.route.other"]["uses"])
        self.assertEqual(["login_required"], units["auth.route.secret"]["facts"]["guards"])
        self.assertNotIn("app.setup.shop", units["auth.route.login"]["uses"])

    def test_without_a_login_view_the_guard_gives_no_edge(self):
        files = dict(self.FILES)
        files["shop/__init__.py"] = files["shop/__init__.py"].replace("login.login_view = 'auth.login'\n", "")
        _, units = read(files)
        self.assertNotIn("app.setup.shop", units["auth.route.secret"]["uses"])
        self.assertEqual(["login_required"], units["auth.route.secret"]["facts"]["guards"])

    def test_a_setting_that_is_read_gives_its_key_and_the_class_that_has_it(self):
        _, units = read(self.FILES)
        self.assertEqual(["PER_PAGE"], units["auth.route.secret"]["facts"]["settings"])
        self.assertIn("config.class.Config", units["auth.route.secret"]["uses"])
        self.assertEqual(["NOWHERE"], units["auth.route.other"]["facts"]["settings"])
        self.assertNotIn("config.class.Config", units["auth.route.other"]["uses"])

    def test_a_setting_two_classes_have_gives_no_edge(self):
        files = dict(self.FILES, **{"other.py": "class Test:\n    PER_PAGE = 2\n"})
        _, units = read(files)
        self.assertEqual(["PER_PAGE"], units["auth.route.secret"]["facts"]["settings"])
        self.assertFalse([used for used in units["auth.route.secret"]["uses"] if ".class." in used])


class ProxyTests(unittest.TestCase):
    MODELS = ("from shop import db, login\n"
              "class User(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    name = db.Column(db.String(9))\n"
              "    def follow(self, other):\n        pass\n"
              "class Team(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    def follow(self, other):\n        pass\n"
              "@login.user_loader\ndef load(id):\n    return db.session.get(User, int(id))\n")
    FILES = {
        "shop/__init__.py": "from flask_sqlalchemy import SQLAlchemy\nfrom flask_login import LoginManager\ndb = SQLAlchemy()\nlogin = LoginManager()\n",
        "shop/models.py": MODELS,
        "shop/views.py": (HEAD + "from flask_login import current_user, logout_user\nimport flask_login\napp = Flask(__name__)\n"
                          "@app.route('/f')\ndef follow():\n    current_user.follow(1)\n    return 'x'\n"
                          "@app.route('/n')\ndef rename():\n    current_user.name = 'x'\n    return 'x'\n"
                          "@app.route('/o')\ndef out():\n    logout_user.follow(1)\n    return 'x'\n"
                          "@app.route('/p')\ndef plain():\n    return 'x'\n"),
        "shop/templates/page.html": "{% if current_user.is_authenticated %}{{ current_user.follow(other) }}{% endif %}",
        "shop/templates/none.html": "<p>{{ user.name }}</p>",
    }

    def test_a_method_called_through_the_declared_name_is_traced_to_the_class_the_hook_gives(self):
        _, units = read(self.FILES)
        follow = units["views.route.follow"]
        self.assertEqual(["models.function.User.follow", "models.hook.load", "table.user"], follow["uses"])
        self.assertEqual(["current_user"], follow["facts"]["through"])
        self.assertNotIn("by_name", follow["facts"])
        self.assertNotIn("by_name_unclear", follow["facts"])

    def test_an_attribute_set_through_the_declared_name_uses_the_table_and_the_hook(self):
        _, units = read(self.FILES)
        self.assertEqual(["models.hook.load", "table.user"], units["views.route.rename"]["uses"])

    def test_a_template_reads_the_declared_name_without_an_import(self):
        _, units = read(self.FILES)
        page = units["app.template.page"]
        self.assertEqual(["models.function.User.follow", "models.hook.load", "table.user"], page["uses"])
        self.assertEqual(["current_user"], page["facts"]["through"])
        self.assertNotIn("by_name_unclear", page["facts"])
        self.assertNotIn("through", units["app.template.none"]["facts"])

    def test_a_template_that_reads_the_declared_name_keeps_its_forms(self):
        files = dict(self.FILES, **{"shop/templates/both.html": "{{ current_user.name }}<form method='post'>{{ form.hidden_tag() }}</form>",
                                    "shop/forms.py": "from flask_wtf import FlaskForm\nclass Empty(FlaskForm):\n    pass\n"})
        files["shop/views.py"] += "from shop.forms import Empty\n@app.route('/b', methods=['POST'])\ndef both():\n    return render_template('both.html', form=Empty())\n"
        _, units = read(files)
        self.assertEqual(("forms.form.Empty", ["views.route.both"]), (units["app.form.both"]["facts"]["of"], units["app.form.both"]["facts"]["posts_to"]))

    def test_another_name_of_the_library_and_an_app_without_it_give_nothing(self):
        _, units = read(self.FILES)
        self.assertEqual([], units["views.route.out"]["uses"])
        self.assertNotIn("through", units["views.route.out"]["facts"])
        self.assertEqual([], units["views.route.plain"]["uses"])

    def test_a_hook_that_names_two_classes_gives_the_edge_to_the_hook_only(self):
        files = dict(self.FILES, **{"shop/models.py": self.MODELS.replace("db.session.get(User, int(id))", "db.session.get(User, int(id)) or Team()")})
        _, units = read(files)
        self.assertEqual(["models.hook.load"], units["views.route.follow"]["uses"])
        self.assertEqual(["current_user"], units["views.route.follow"]["facts"]["through"])


class ReceiverTests(unittest.TestCase):
    FILES = {
        "shop/__init__.py": "from flask_sqlalchemy import SQLAlchemy\ndb = SQLAlchemy()\nNAMES = []\n",
        "shop/models.py": ("from shop import db\n"
                           "class Cart(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n"
                           "    def add(self, item):\n        pass\n    def append(self, item):\n        pass\n    def get(self, key):\n        pass\n"
                           "    def count(self):\n        return 0\n"
                           "class Shelf(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    def count(self):\n        return 1\n"),
        "shop/views.py": ("from shop import db, NAMES\nfrom shop.models import Cart, Shelf\n"
                          "def save(c):\n    db.session.add(c)\n    db.session.get(Cart, 1)\n    NAMES.append('x')\n"
                          "def collect():\n    names = []\n    names.append('x')\n    found = {key: 1 for key in names}\n    found.get('x')\n    text = open('f')\n    text.count('a')\n"
                          "def made():\n    cart = Cart()\n    cart.add(1)\n    cart.count()\n"
                          "def given(cart):\n    cart.add(1)\n    cart.count()\n"
                          "def either(flag):\n    x = []\n    if flag:\n        x = Cart()\n    x.append(1)\n"),
    }

    def test_a_receiver_made_by_a_library_or_as_a_plain_value_is_no_object_of_the_app(self):
        _, units = read(self.FILES)
        self.assertEqual(["app.setup.shop", "table.cart"], units["views.function.save"]["uses"])
        self.assertEqual([], units["views.function.collect"]["uses"])
        for name in ("save", "collect"):
            self.assertFalse({"by_name", "by_name_unclear"} & set(units[f"views.function.{name}"]["facts"]), name)

    def test_a_receiver_made_from_the_class_is_traced_also_when_two_classes_share_the_name(self):
        _, units = read(self.FILES)
        made = units["views.function.made"]
        self.assertEqual(["models.function.Cart.add", "models.function.Cart.count", "table.cart"], made["uses"])
        self.assertFalse({"by_name", "by_name_unclear"} & set(made["facts"]))

    def test_a_parameter_stays_a_guess_that_says_so(self):
        _, units = read(self.FILES)
        given = units["views.function.given"]
        self.assertEqual(["models.function.Cart.add"], given["uses"])
        self.assertEqual((["add"], ["count"]), (given["facts"]["by_name"], given["facts"]["by_name_unclear"]))

    def test_a_name_made_two_ways_is_a_guess_and_not_known(self):
        _, units = read(self.FILES)
        either = units["views.function.either"]
        self.assertEqual(["append"], either["facts"]["by_name"])
        self.assertIn("models.function.Cart.append", either["uses"])


class TableTests(unittest.TestCase):
    MODELS = ("import sqlalchemy as sa\nfrom shop import db\n"
              "followers = sa.Table('followers', db.metadata,\n    sa.Column('a_id', sa.Integer, sa.ForeignKey('user.id'), primary_key=True),\n"
              "    sa.Column('b_id', sa.Integer, sa.ForeignKey('user.id'), primary_key=True))\n"
              "class User(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    boss_id = db.Column(db.Integer, db.ForeignKey('user.id'))\n"
              "    posts = db.relationship('Post', back_populates='author')\n"
              "    following = db.relationship('User', secondary=followers)\n"
              "    stamp = db.Column(db.DateTime, default=lambda: now(utc))\n    stars = db.Column(db.Integer, default=0)\n"
              "    made = db.Column(db.DateTime, server_default=db.text('CURRENT_TIMESTAMP'))\n"
              "    def follow(self, other):\n        self.following.add(other)\n"
              "    def latest(self):\n        return User.posts\n"
              "class Post(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    user_id = db.Column(db.Integer, db.ForeignKey('user.id'))\n"
              "    author = db.relationship('User', back_populates='posts')\n")
    FILES = {"shop/__init__.py": "from flask_sqlalchemy import SQLAlchemy\ndb = SQLAlchemy()\n", "shop/models.py": MODELS}

    def test_a_table_uses_only_what_its_keys_point_to(self):
        _, units = read(self.FILES)
        self.assertEqual([], units["table.user"]["uses"])
        self.assertEqual(["table.user"], units["table.post"]["uses"])
        self.assertEqual(["table.user"], units["table.followers"]["uses"])
        self.assertEqual(["posts", "following"], [relation["name"] for relation in units["table.user"]["facts"]["relations"]])

    def test_code_that_reads_a_relation_uses_the_tables_behind_it(self):
        _, units = read(self.FILES)
        self.assertEqual(["table.followers", "table.user"], units["models.function.User.follow"]["uses"])
        self.assertEqual(["table.post", "table.user"], units["models.function.User.latest"]["uses"])

    def test_a_call_on_a_relation_of_a_class_is_no_call_by_name(self):
        files = dict(self.FILES, **{"shop/more.py": "from shop import db\nfrom shop.models import User\n"
                                    "class Basket(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n    def add(self, item):\n        pass\n"
                                    "def pair(a, b):\n    User.following.add(b)\n"
                                    "def loose(user, b):\n    user.following.add(b)\n"})
        _, units = read(files)
        self.assertEqual(["table.followers", "table.user"], units["more.function.pair"]["uses"])
        self.assertNotIn("by_name", units["more.function.pair"]["facts"])
        self.assertNotIn("by_name", units["models.function.User.follow"]["facts"])
        self.assertEqual(["table.followers", "table.user"], units["models.function.User.follow"]["uses"])
        self.assertEqual((["add"], ["more.function.Basket.add"]), (units["more.function.loose"]["facts"]["by_name"], units["more.function.loose"]["uses"]))

    def test_a_default_of_the_code_is_kept_as_written_and_is_not_the_databases(self):
        _, units = read(self.FILES)
        columns = {column["name"]: column for column in units["table.user"]["facts"]["columns"]}
        self.assertEqual("lambda: now(utc)", columns["stamp"]["app_default"])
        self.assertEqual((0, False), (columns["stars"]["app_default"], "default" in columns["stars"]))
        self.assertEqual(("CURRENT_TIMESTAMP", False), (columns["made"]["default"], "app_default" in columns["made"]))

    def test_a_sql_column_never_has_a_default_of_the_code(self):
        _, units = read({"schema.sql": "CREATE TABLE note (id INTEGER PRIMARY KEY, made TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP);"})
        self.assertFalse([column for column in units["table.note"]["facts"]["columns"] if "app_default" in column])


class FormTests(unittest.TestCase):
    FILES = {
        "app.py": (HEAD + "from flask_wtf import FlaskForm\nfrom wtforms import StringField\napp = Flask(__name__)\n"
                   "class Named(FlaskForm):\n    name = StringField('Name')\n"
                   "@app.route('/a', methods=['GET', 'POST'])\ndef a():\n    return render_template('a.html', form=Named())\n"
                   "@app.route('/b', methods=['GET', 'POST'])\ndef b():\n    return render_template('b.html', form=Named())\n"
                   "@app.route('/c', methods=['GET', 'POST'])\ndef c():\n    return render_template('c.html', form=Named())\n"
                   "@app.route('/d')\ndef d():\n    return render_template('d.html')\n"),
        "templates/macros.html": ("{% macro quick(form, method='post') %}\n<form method=\"{{ method }}\" onsubmit=\"return check()\">\n"
                                  "  {{ form.hidden_tag() }}\n  <input type=\"hidden\" name=\"via\" value=\"macro\">\n"
                                  "  {% for field in form %}{{ field() }}{% endfor %}\n</form>\n{% endmacro %}\n"),
        "templates/a.html": "{% import 'macros.html' as m %}\n{{ m.quick(form) }}\n",
        "templates/b.html": "<form method=\"post\">{{ form.hidden_tag() }}{{ form.name() }}</form>\n",
        "templates/c.html": "{% import 'lib/forms.html' as lib %}\n{{ lib.render(form) }}\n",
        "templates/d.html": "<form method=\"get\"></form>\n",
    }

    def test_a_macro_form_has_what_its_macros_html_writes_and_points_to_its_class(self):
        _, units = read(self.FILES)
        self.assertEqual({"macro": "quick", "method": "POST", "action": "", "fields": [{"name": "via", "type": "hidden"}], "script": ["onsubmit"],
                          "draws": ["form.hidden_tag", "form.*"], "of": "app.form.Named", "posts_to": ["app.route.a"]}, units["app.form.a"]["facts"])

    def test_a_written_form_that_draws_a_class_has_no_empty_fields(self):
        _, units = read(self.FILES)
        self.assertEqual({"method": "POST", "action": "", "script": [], "draws": ["form.hidden_tag", "form.name"], "of": "app.form.Named",
                          "posts_to": ["app.route.b"]}, units["app.form.b"]["facts"])

    def test_a_form_written_whole_by_hand_keeps_its_fields_also_when_empty(self):
        _, units = read(self.FILES)
        self.assertEqual({"method": "GET", "action": "", "fields": [], "submits": [], "script": []}, units["app.form.d"]["facts"])

    def test_a_librarys_macro_has_none_of_the_three_and_says_its_macro(self):
        _, units = read(self.FILES)
        self.assertEqual({"macro": "render", "of": "app.form.Named"}, units["app.form.c"]["facts"])

    def test_no_units_class_is_an_id(self):
        _, units = read(self.FILES)
        self.assertFalse([unit["id"] for unit in units.values() if unit["facts"].get("class") in units])
        self.assertEqual("Named", units["app.form.Named"]["facts"].get("class", "Named"))


if __name__ == "__main__":
    unittest.main()
