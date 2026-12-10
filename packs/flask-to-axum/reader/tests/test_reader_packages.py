"""The reader on a second small Flask app of another shape (tests/app2): blueprints as packages, model
classes, form classes, error handlers, commands made in a function, migrations and translations.

    python -m unittest discover -s packs/flask-to-axum/reader/tests
"""

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import flask_reader  # noqa: E402

APP = Path(__file__).resolve().parent / "app2"


class PackageShapeTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.inventory = flask_reader.inventory(APP, "abc123")
        cls.units = {unit["id"]: unit for unit in cls.inventory["units"]}

    def kinds(self, kind):
        return sorted(unit["id"] for unit in self.units.values() if unit["kind"] == kind)

    def test_every_unit_has_a_file_and_uses_only_units_that_are_there(self):
        for unit in self.units.values():
            self.assertTrue(unit["kind"] and unit["namespace"] and unit["name"], unit["id"])
            self.assertRegex(unit["namespace"], r"^[A-Za-z0-9_-]+$", unit["id"])
            self.assertTrue((APP / unit["file"]).is_file(), unit["id"])
            self.assertGreaterEqual(unit["line"], 1, unit["id"])
            for used in unit["uses"]:
                self.assertIn(used, self.units, unit["id"])

    # ---- modules

    def test_a_file_in_a_blueprints_package_belongs_to_the_blueprint(self):
        self.assertEqual("club/members/routes.py", self.units["members.route.join"]["file"])
        self.assertEqual("club/members/mail.py", self.units["members.function.send_welcome"]["file"])
        self.assertEqual("club/errors/handlers.py", self.units["errors.hook.not_found"]["file"])

    def test_two_files_of_one_name_are_told_apart_by_their_package(self):
        self.assertEqual("club/mail.py", self.units["mail.function.send"]["file"])
        self.assertEqual(["mail.function.send"], self.units["members.function.send_welcome"]["uses"])

    def test_no_module_is_named_after_a_file_of_a_blueprints_package(self):
        self.assertFalse({"routes", "forms", "handlers"} & {unit["namespace"] for unit in self.units.values()})

    # ---- routes

    def test_a_route_gets_the_prefix_its_blueprint_is_registered_with(self):
        join = self.units["members.route.join"]
        self.assertEqual("/members/join", join["facts"]["path"])
        self.assertEqual("members.join", join["facts"]["endpoint"])
        self.assertEqual(["GET", "POST"], join["facts"]["methods"])

    def test_a_route_with_two_addresses_keeps_both(self):
        index = self.units["members.route.index"]
        self.assertEqual("/members/", index["facts"]["path"])
        self.assertEqual([{"path": "/members/list", "endpoint": "members.index"}], index["facts"]["also_at"])

    def test_a_route_uses_the_form_it_makes_and_the_models_it_names(self):
        self.assertEqual(
            ["app.setup.club", "members.form.JoinForm", "members.function.send_welcome", "members.route.index", "members.template.join", "table.member"],
            self.units["members.route.join"]["uses"])
        self.assertEqual(["app.setup.club", "members.form.LeaveForm", "members.route.index", "table.team_members"], self.units["members.route.leave"]["uses"])

    def test_a_message_in_a_translation_call_is_found(self):
        self.assertEqual(["Welcome, %(name)s!"], self.units["members.route.join"]["facts"]["messages"])

    # ---- tables

    def test_a_model_class_is_a_table(self):
        self.assertEqual(["table.basket", "table.crate", "table.member", "table.member_note", "table.team_members", "table.teams", "table.visit"], self.kinds("table"))
        member = self.units["table.member"]
        self.assertEqual(("db", "member", "club/models.py", 17), (member["namespace"], member["name"], member["file"], member["line"]))
        self.assertEqual("Member", member["facts"]["class"])

    def test_a_table_is_named_as_the_class_says_or_as_the_library_derives_it(self):
        self.assertEqual("MemberNote", self.units["table.member_note"]["facts"]["class"])
        self.assertEqual("Team", self.units["table.teams"]["facts"]["class"])

    def test_a_typed_column_has_its_type_its_key_and_its_rules(self):
        self.assertEqual([
            {"name": "id", "type": "int", "nullable": False, "key": True},
            {"name": "name", "type": "String(40)", "nullable": False, "unique": True, "index": True},
            {"name": "about", "type": "String(140)", "nullable": True},
            {"name": "joined", "type": "datetime", "nullable": False, "app_default": "lambda: datetime.now()"},
        ], self.units["table.member"]["facts"]["columns"])

    def test_a_classic_column_has_its_type_its_key_and_its_rules(self):
        self.assertEqual([
            {"name": "id", "type": "Integer", "nullable": False, "key": True},
            {"name": "title", "type": "String(60)", "unique": True, "nullable": False},
        ], self.units["table.teams"]["facts"]["columns"])

    def test_a_column_says_what_it_refers_to(self):
        note = self.units["table.member_note"]
        self.assertEqual({"name": "member_id", "type": "int", "nullable": False, "index": True, "refers": "member.id"}, note["facts"]["columns"][2])
        self.assertEqual([{"column": "member_id", "table": "member"}], note["facts"]["references"])
        self.assertEqual(["table.member"], note["uses"])

    def test_an_association_table_is_a_table(self):
        link = self.units["table.team_members"]
        self.assertEqual(("db", "club/models.py", 9), (link["namespace"], link["file"], link["line"]))
        self.assertEqual([
            {"name": "member_id", "type": "Integer", "nullable": False, "key": True, "refers": "member.id"},
            {"name": "team_id", "type": "Integer", "nullable": False, "key": True, "refers": "teams.id"},
        ], link["facts"]["columns"])
        self.assertEqual(["table.member", "table.teams"], link["uses"])

    def test_a_relation_names_its_other_side_and_its_association_table(self):
        self.assertEqual([
            {"name": "notes", "to": "member_note", "back_populates": "member"},
            {"name": "teams", "to": "teams", "secondary": "team_members", "back_populates": "members"},
        ], self.units["table.member"]["facts"]["relations"])
        self.assertEqual([], self.units["table.member"]["uses"])
        self.assertEqual([{"name": "members", "to": "member", "secondary": "team_members", "back_populates": "teams"}],
                         self.units["table.teams"]["facts"]["relations"])

    def test_a_typed_column_and_a_classic_column_without_the_word_differ_in_nullable(self):
        # Mapped[str] is not null. Column(String) without nullable may be null.
        self.assertFalse(self.units["table.member"]["facts"]["columns"][1]["nullable"])
        self.assertEqual({"name": "note", "type": "String(20)", "nullable": True}, self.units["table.visit"]["facts"]["columns"][1])

    def test_a_model_in_a_blueprints_package_is_in_db(self):
        visit = self.units["table.visit"]
        self.assertEqual(("db", "club/members/models.py"), (visit["namespace"], visit["file"]))

    def test_an_abstract_model_is_a_class_with_its_columns_and_a_mixin_reads_the_same(self):
        stamped, noted = self.units["stock.class.Stamped"], self.units["stock.class.Noted"]
        self.assertEqual(("class", "stock", "Stamped", 4), (stamped["kind"], stamped["namespace"], stamped["name"], stamped["line"]))
        self.assertEqual({"abstract": True, "columns": [{"name": "id", "type": "Integer", "nullable": False, "key": True}]}, stamped["facts"])
        self.assertEqual({"columns": [{"name": "note", "type": "String(30)", "nullable": True}]}, noted["facts"])
        self.assertNotIn("table.stamped", self.units)
        self.assertNotIn("table.noted", self.units)

    def test_a_method_of_an_abstract_model_is_of_its_class(self):
        self.assertEqual({"of": "stock.class.Stamped", "class": "Stamped"}, self.units["stock.function.Stamped.touch"]["facts"])
        self.assertEqual(["stock.class.Stamped"], self.units["stock.function.Stamped.touch"]["uses"])

    def test_a_model_made_from_a_class_uses_it_and_has_the_columns_it_inherits(self):
        crate = self.units["table.crate"]
        self.assertEqual([
            {"name": "note", "type": "String(30)", "nullable": True, "from": "Noted"},
            {"name": "id", "type": "Integer", "nullable": False, "key": True, "from": "Stamped"},
            {"name": "label", "type": "String(20)", "nullable": False},
        ], crate["facts"]["columns"])
        self.assertEqual(["stock.class.Noted", "stock.class.Stamped"], crate["uses"])

    def test_a_call_on_the_own_object_is_traced_to_the_class_it_is_made_from(self):
        refresh = self.units["stock.function.Crate.refresh"]
        self.assertEqual(["stock.function.Noted.clear", "stock.function.Stamped.touch", "table.crate"], refresh["uses"])
        self.assertFalse({"by_name", "by_name_unclear"} & set(refresh["facts"]))

    # ---- methods

    def test_a_method_is_a_function_of_its_files_module_named_with_its_class(self):
        join = self.units["models.function.Member.join"]
        self.assertEqual(("function", "models", "Member.join", "club/models.py", 29),
                         (join["kind"], join["namespace"], join["name"], join["file"], join["line"]))
        self.assertEqual({"of": "table.member", "class": "Member"}, join["facts"])
        self.assertEqual(["table.member", "table.team_members", "table.teams"], join["uses"])
        self.assertEqual("members", self.units["members.function.Visit.rename"]["namespace"])

    def test_a_static_method_says_so(self):
        self.assertEqual({"of": "table.member", "class": "Member", "static": True}, self.units["models.function.Member.find"]["facts"])

    def test_a_method_the_language_calls_is_no_unit_and_stays_with_its_table(self):
        self.assertEqual([{"name": "__repr__", "line": 26}], self.units["table.member"]["facts"]["methods"])
        self.assertNotIn("models.function.Member.__repr__", self.units)
        self.assertNotIn("methods", self.units["table.teams"]["facts"])

    def test_a_method_the_form_library_calls_is_no_unit(self):
        self.assertNotIn("members.function.JoinForm.validate_name", self.units)
        self.assertEqual(["validate_name"], self.units["members.form.JoinForm"]["facts"]["validate_methods"])

    def test_a_call_on_the_class_is_traced_and_a_call_by_name_is_said_to_be_one(self):
        add = self.units["members.route.add_to_team"]
        self.assertIn("models.function.Member.find", add["uses"])
        self.assertIn("models.function.Member.join", add["uses"])
        self.assertEqual(["join"], add["facts"]["by_name"])

    def test_a_join_of_a_text_or_of_another_library_is_no_call_to_the_method(self):
        # The route "join" has no call to the method. add_to_team has one, beside ", ".join and os.path.join.
        self.assertNotIn("models.function.Member.join", self.units["members.route.join"]["uses"])
        self.assertNotIn("by_name", self.units["members.route.join"]["facts"])
        calls = [unit["id"] for unit in self.units.values() if "models.function.Member.join" in unit["uses"]]
        self.assertEqual(["members.route.add_to_team", "members.template.either"], calls)

    def test_a_route_that_only_joins_texts_and_paths_calls_no_method_by_name(self):
        # No other call hides the rule here: without it, ", ".join or os.path.join would be Member.join.
        labels = self.units["members.route.labels"]
        self.assertNotIn("by_name", labels["facts"])
        self.assertEqual([], labels["uses"])

    def test_a_receiver_the_reader_knows_is_traced_or_gives_no_edge(self):
        # names = [] and db = SQLAlchemy() are no objects of the app; basket = Basket() is one of that class.
        fill = self.units["members.route.fill"]
        self.assertEqual(["app.setup.club", "members.function.Basket.add", "members.function.Basket.count", "table.basket"], fill["uses"])
        self.assertFalse({"by_name", "by_name_unclear"} & set(fill["facts"]))

    def test_a_receiver_the_reader_knows_nothing_of_stays_a_guess(self):
        refill = self.units["members.function.refill"]
        self.assertEqual((["members.function.Basket.append"], ["append"]), (refill["uses"], refill["facts"]["by_name"]))

    def test_a_table_uses_only_what_its_keys_point_to(self):
        self.assertEqual({"table.basket": [], "table.crate": ["stock.class.Noted", "stock.class.Stamped"], "table.member": [], "table.member_note": ["table.member"], "table.team_members": ["table.member", "table.teams"],
                          "table.teams": [], "table.visit": []}, {unit_id: self.units[unit_id]["uses"] for unit_id in self.kinds("table")})

    def test_a_name_two_classes_share_gives_no_edge(self):
        add = self.units["members.route.add_to_team"]
        self.assertEqual(["rename"], add["facts"]["by_name_unclear"])
        self.assertFalse([used for used in add["uses"] if used.endswith(".rename")])

    def test_a_template_calls_a_method_by_name_too(self):
        either = self.units["members.template.either"]
        self.assertEqual(["join"], either["facts"]["by_name"])
        self.assertEqual(["rename"], either["facts"]["by_name_unclear"])
        self.assertEqual(["models.function.Member.join"], either["uses"])

    def test_a_test_file_is_not_read(self):
        self.assertFalse([unit["id"] for unit in self.units.values() if unit["file"] == "tests.py"])

    # ---- forms

    def test_a_form_class_is_a_form(self):
        self.assertEqual(["members.form.EmptyForm", "members.form.JoinForm", "members.form.LeaveForm", "members.form.both.1", "members.form.both.2",
                          "members.form.either", "members.form.index", "members.form.join", "members.form.lib", "members.form.quit"],
                         self.kinds("form"))
        join = self.units["members.form.JoinForm"]
        self.assertEqual(("members", "JoinForm", "club/members/forms.py", 10), (join["namespace"], join["name"], join["file"], join["line"]))

    def test_a_form_class_has_its_fields_their_labels_and_their_validators(self):
        self.assertEqual([
            {"name": "name", "kind": "StringField", "label": "Name",
             "validators": [{"name": "DataRequired"}, {"name": "Length", "min": 2, "max": 40}]},
            {"name": "about", "kind": "TextAreaField", "label": "About you", "validators": [{"name": "Length", "max": 140}]},
            {"name": "password", "kind": "PasswordField", "label": "Password", "validators": [{"name": "DataRequired"}]},
            {"name": "password2", "kind": "PasswordField", "label": "Repeat password",
             "validators": [{"name": "DataRequired"}, {"name": "EqualTo", "args": ["password"]}]},
            {"name": "submit", "kind": "SubmitField", "label": "Join", "validators": []},
        ], self.units["members.form.JoinForm"]["facts"]["fields"])

    def test_a_form_class_names_its_validate_methods_and_what_they_say(self):
        join = self.units["members.form.JoinForm"]
        self.assertEqual(["validate_name"], join["facts"]["validate_methods"])
        self.assertEqual(["That name is taken."], join["facts"]["messages"])
        self.assertEqual(["app.setup.club", "table.member"], join["uses"])

    def test_a_form_class_made_from_another_uses_it(self):
        self.assertEqual(["members.form.EmptyForm"], self.units["members.form.LeaveForm"]["uses"])
        self.assertEqual([], self.units["members.form.LeaveForm"]["facts"]["fields"])

    def test_a_form_in_a_macro_is_not_a_form_of_the_app(self):
        self.assertNotIn("app.form.forms", self.units)
        self.assertEqual(["field_row", "quick_form"], self.units["app.template.forms"]["facts"]["macros"])
        self.assertEqual(["quick_form"], self.units["app.template.forms"]["facts"]["form_macros"])

    def test_a_form_written_in_a_template_stays_a_form(self):
        self.assertEqual("POST", self.units["members.form.index"]["facts"]["method"])
        self.assertEqual(["members.route.leave", "members.template.index"], self.units["members.form.index"]["uses"])

    def test_a_template_form_that_draws_a_form_class_says_so_and_uses_it(self):
        quit = self.units["members.form.quit"]
        self.assertEqual(["form.hidden_tag", "form.submit"], quit["facts"]["draws"])
        self.assertEqual("members.form.LeaveForm", quit["facts"]["of"])
        self.assertEqual(["members.form.LeaveForm", "members.route.quit", "members.template.quit"], quit["uses"])

    def test_a_template_form_written_out_by_hand_draws_nothing(self):
        self.assertNotIn("draws", self.units["members.form.index"]["facts"])
        self.assertNotIn("of", self.units["members.form.index"]["facts"])

    def test_a_template_that_two_routes_render_with_two_classes_gets_no_edge(self):
        either = self.units["members.form.either"]
        self.assertEqual(["form.hidden_tag"], either["facts"]["draws"])
        self.assertNotIn("of", either["facts"])
        self.assertEqual(["members.template.either"], either["uses"])

    def test_a_call_of_a_macro_that_draws_a_form_is_a_form_with_the_macros_defaults(self):
        join = self.units["members.form.join"]
        self.assertEqual({"macro": "quick_form", "method": "POST", "action": "", "script": [], "draws": ["form.hidden_tag", "form.*"],
                          "of": "members.form.JoinForm", "posts_to": ["members.route.join"]}, join["facts"])
        self.assertEqual(("members", "club/templates/members/join.html", 3), (join["namespace"], join["file"], join["line"]))
        self.assertEqual(["app.template.forms", "members.form.JoinForm", "members.route.join", "members.template.join"], join["uses"])

    def test_an_argument_of_the_call_wins_over_the_macros_default(self):
        first = self.units["members.form.both.1"]
        self.assertEqual(("GET", "members.index", "members.form.JoinForm"), (first["facts"]["method"], first["facts"]["action"], first["facts"]["of"]))
        self.assertIn("members.route.index", first["uses"])

    def test_two_calls_in_one_template_are_two_forms(self):
        second = self.units["members.form.both.2"]
        self.assertEqual({"macro": "quick_form", "method": "POST", "action": "", "script": [], "draws": ["other.hidden_tag", "other.*"],
                          "of": "members.form.EmptyForm"}, second["facts"])
        self.assertEqual(4, second["line"])

    def test_a_call_of_a_macro_without_a_form_is_no_form(self):
        self.assertNotIn("members.form.both.3", self.units)
        self.assertEqual(["field_row", "quick_form"], self.units["app.template.forms"]["facts"]["macros"])

    def test_a_macro_of_a_library_that_is_given_a_form_class_is_a_form_without_a_method(self):
        # The macro's file is not in the app: the unit says what the call says, and the running app judges the rest.
        lib = self.units["members.form.lib"]
        self.assertEqual({"macro": "quick_form", "of": "members.form.LeaveForm"}, lib["facts"])
        self.assertEqual(["members.form.LeaveForm", "members.template.lib"], lib["uses"])
        self.assertNotIn("members.form.lib.2", self.units)

    # ---- hooks

    def test_a_function_a_decorator_hands_to_the_framework_is_a_hook(self):
        self.assertEqual("user_loader", self.units["models.hook.load_member"]["facts"]["when"])
        self.assertEqual("shell_context_processor", self.units["run.hook.shell_context"]["facts"]["when"])
        self.assertNotIn("models.function.load_member", self.units)
        self.assertNotIn("run.function.shell_context", self.units)

    def test_an_error_handler_says_what_it_handles(self):
        self.assertEqual({"when": "app_errorhandler", "handles": 404, "renders": ["errors/404.html"]}, self.units["errors.hook.not_found"]["facts"])
        self.assertEqual({"when": "app_errorhandler", "handles": "ValueError"}, self.units["errors.hook.bad_value"]["facts"])
        self.assertEqual(["errors.template.404"], self.units["errors.hook.not_found"]["uses"])

    def test_a_hook_in_a_package_belongs_to_its_blueprint(self):
        self.assertEqual("before_app_request", self.units["members.hook.remember_visit"]["facts"]["when"])

    # ---- commands

    def test_a_command_made_inside_a_function_is_a_command(self):
        self.assertEqual({"name": "roster", "derived": True, "is_group": True}, self.units["cli.command.roster"]["facts"])
        self.assertEqual({"name": "export", "derived": True, "group": "roster", "arguments": ["team"], "options": ["--all"]}, self.units["cli.command.export"]["facts"])
        self.assertEqual({"name": "wipe", "group": "roster"}, self.units["cli.command.wipe_roster"]["facts"])
        self.assertEqual("function", self.units["cli.function.register"]["kind"])

    def test_a_command_of_a_blueprint_is_a_command(self):
        self.assertEqual({"name": "cache", "derived": True, "is_group": True}, self.units["tools.command.cache"]["facts"])
        self.assertEqual({"name": "clear", "derived": True, "group": "cache"}, self.units["tools.command.clear"]["facts"])

    def test_a_commands_name_is_what_a_user_types_and_says_when_it_was_derived(self):
        self.assertEqual({"name": "sync-all", "derived": True, "group": "cache"}, self.units["tools.command.sync_all"]["facts"])
        self.assertEqual("sync_all", self.units["tools.command.sync_all"]["name"])
        self.assertNotIn("derived", self.units["cli.command.wipe_roster"]["facts"])

    def test_no_command_is_left_as_a_plain_function(self):
        self.assertEqual(["app.function.create_app", "cli.function.register", "mail.function.send", "members.function.Basket.add", "members.function.Basket.append",
                          "members.function.Basket.count", "members.function.Basket.get", "members.function.Visit.rename", "members.function.refill",
                          "members.function.send_welcome", "models.function.Member.find", "models.function.Member.join",
                          "models.function.Team.rename", "stock.function.Crate.refresh", "stock.function.Noted.clear", "stock.function.Stamped.touch"],
                         self.kinds("function"))

    # ---- what is not a unit

    def test_migrations_are_not_units_and_the_inventory_says_they_are_there(self):
        self.assertFalse([unit["id"] for unit in self.units.values() if unit["file"].startswith("migrations/")])
        self.assertEqual({"folders": ["migrations"], "versions": 2}, self.inventory["facts"]["migrations"])

    def test_translations_are_not_units_and_the_inventory_lists_the_languages(self):
        self.assertFalse([unit["id"] for unit in self.units.values() if "translations" in unit["file"]])
        self.assertEqual({"folders": ["club/translations"], "languages": ["de", "nl"]}, self.inventory["facts"]["translations"])

    def test_an_app_without_migrations_or_translations_says_nothing_of_them(self):
        self.assertEqual({}, flask_reader.inventory(APP.parent / "app", None)["facts"])

    def test_the_route_comparison_reads_every_address_of_a_route(self):
        import json
        import tempfile

        import verify_routes

        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "inventory.json"
            path.write_text(json.dumps(self.inventory), encoding="utf-8")
            routes = verify_routes.inventory_routes(str(path))
        self.assertEqual({("/members/", "GET"), ("/members/", "POST"), ("/members/list", "GET"), ("/members/list", "POST"),
                          ("/members/join", "GET"), ("/members/join", "POST"), ("/members/leave/<int:id>", "POST"),
                          ("/members/teams/<int:id>/add/<name>", "POST"), ("/members/quit", "GET"), ("/members/quit", "POST"),
                          ("/members/first", "GET"), ("/members/second", "GET"),
                          ("/members/both", "GET"), ("/members/lib", "GET"), ("/members/labels", "GET"), ("/members/basket/<int:id>", "POST")}, routes)

    def test_a_sql_table_and_a_model_of_the_same_table_give_the_same_columns(self):
        import tempfile

        sql = "CREATE TABLE note (\n  id INTEGER PRIMARY KEY AUTOINCREMENT,\n  title TEXT UNIQUE NOT NULL,\n  body TEXT,\n" \
              "  stars INTEGER NOT NULL DEFAULT 0,\n  owner_id INTEGER NOT NULL,\n  FOREIGN KEY (owner_id) REFERENCES owner (id)\n);\n"
        model = "class Note(db.Model):\n    id = db.Column(db.Integer, primary_key=True)\n" \
                "    title = db.Column(db.Text, unique=True, nullable=False)\n    body = db.Column(db.Text)\n" \
                "    stars = db.Column(db.Integer, nullable=False, server_default=db.text('0'), default=5)\n" \
                "    owner_id = db.Column(db.Integer, db.ForeignKey('owner.id'), nullable=False)\n"
        columns, uses = [], []
        for name, content in (("schema.sql", sql), ("models.py", model)):
            with tempfile.TemporaryDirectory() as folder:
                (Path(folder) / name).write_text(content, encoding="utf-8")
                table = next(unit for unit in flask_reader.inventory(Path(folder), None)["units"] if unit["id"] == "table.note")
                uses.append(table["uses"])
                columns.append([{key: value for key, value in column.items() if key not in ("type", "rules")} for column in table["facts"]["columns"]])
        self.assertEqual(5, columns[1][3].pop("app_default"))
        self.assertEqual(columns[0], columns[1])
        self.assertEqual(uses[0], uses[1])
        self.assertEqual({"name": "owner_id", "nullable": False, "refers": "owner.id"}, columns[0][4])
        self.assertEqual({"name": "stars", "nullable": False, "default": 0}, columns[0][3])

    def test_a_default_the_apps_code_gives_is_not_the_databases_default(self):
        # default= is given by the app when it writes a row. The database has a default only for server_default=.
        joined = self.units["table.member"]["facts"]["columns"][3]
        self.assertEqual("lambda: datetime.now()", joined["app_default"])
        self.assertNotIn("default", joined)

    def test_the_same_source_gives_the_same_inventory(self):
        self.assertEqual(self.inventory, flask_reader.inventory(APP, "abc123"))


if __name__ == "__main__":
    unittest.main()
