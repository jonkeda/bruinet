using System.Text.Json.Nodes;
using Bruinet.Migrate;
using Xunit;

namespace Bruinet.WebForms.Reader.Tests;

/// <summary>The reader on the small app in <c>tests/app</c>: each test names what in the app it is about.</summary>
public sealed class ReaderTests
{
    private static readonly string App = FindApp();

    private static readonly Lazy<JsonObject> Read = new(() => WebFormsReader.Read(App, "app", "abc1234", IisRules.Load()));

    private static JsonObject Inventory => Read.Value;

    private static JsonObject Unit(string id)
        => Inventory["units"]!.AsArray().Select(unit => unit!.AsObject()).SingleOrDefault(unit => unit["id"]!.GetValue<string>() == id)
           ?? throw new Xunit.Sdk.XunitException($"No unit {id}; there are: {string.Join(", ", Ids())}");

    private static IEnumerable<string> Ids() => Inventory["units"]!.AsArray().Select(unit => unit!["id"]!.GetValue<string>());

    private static List<string> Strings(JsonNode? node) => node?.AsArray().Select(item => item!.GetValue<string>()).ToList() ?? [];

    private static List<string> Warnings => Strings(Inventory["warnings"]);

    private static string FindApp()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var app = Path.Combine(folder.FullName, "packs", "webforms-to-blazor", "reader", "tests", "app");
            if (Directory.Exists(app))
            {
                return app;
            }
        }

        throw new DirectoryNotFoundException("packs/webforms-to-blazor/reader/tests/app");
    }

    [Fact]
    public void The_inventory_passes_Bruinets_own_check()
    {
        var folder = Directory.CreateTempSubdirectory("webforms-reader").FullName;
        try
        {
            var path = Path.Combine(folder, "inventory.json");
            File.WriteAllText(path, Inventory.ToJsonString());

            var inventory = InventoryFile.Read(path);

            Assert.Empty(InventoryFile.Check(inventory, App));
            Assert.Equal("webforms", inventory.Source.Framework);
            Assert.Equal((InventoryFile.Format, "webforms-reader 0.2"), (inventory.Format, inventory.Reader));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_inventory_is_of_format_2_and_every_unit_has_its_namespace_and_no_module()
    {
        var units = Inventory["units"]!.AsArray().Select(unit => unit!.AsObject()).ToList();

        Assert.Equal(2, Inventory["format"]!.GetValue<int>());
        Assert.All(units, unit => Assert.False(string.IsNullOrEmpty(unit["namespace"]?.GetValue<string>()), unit["id"]!.GetValue<string>()));
        Assert.DoesNotContain(units, unit => unit.ContainsKey("module"));
    }

    [Fact]
    public void An_inventory_of_format_1_is_still_read_by_Bruinet()
    {
        var folder = Directory.CreateTempSubdirectory("webforms-reader").FullName;
        try
        {
            var old = Inventory.DeepClone().AsObject();
            old["format"] = 1;
            foreach (var unit in old["units"]!.AsArray().Select(unit => unit!.AsObject()))
            {
                var space = unit["namespace"]!.DeepClone();
                unit.Remove("namespace");
                unit["module"] = space;
            }

            var path = Path.Combine(folder, "inventory.json");
            File.WriteAllText(path, old.ToJsonString());

            var inventory = InventoryFile.Read(path);

            Assert.Empty(InventoryFile.Check(inventory, App));
            Assert.Equal(Inventory["units"]!.AsArray().Select(unit => unit!["namespace"]!.GetValue<string>()), inventory.Units.Select(unit => unit.Namespace));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_page_answers_at_its_file_its_routes_and_its_folder_when_it_is_the_default_document()
    {
        Assert.Equal(["/", "/Default.aspx"], Strings(Unit("app.page.Default")["at"]));
        Assert.Equal(["/Orders", "/Orders/List.aspx"], Strings(Unit("orders.page.List")["at"]));
        Assert.Equal(["/Orders/Edit.aspx", "/Orders/Edit/{id}"], Strings(Unit("orders.page.Edit")["at"]));
        Assert.Equal("EditOrderRoute", Unit("orders.page.Edit")["facts"]!["routes"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public void A_link_by_route_name_by_relative_path_or_by_a_redirect_is_a_use_of_the_address_only()
    {
        var home = Unit("app.page.Default");
        Assert.Contains("orders.page.List", Strings(home["addresses"]));
        Assert.Contains("app.master.Site", Strings(home["uses"]));
        Assert.DoesNotContain("app.master.Site", Strings(home["addresses"]));

        var list = Unit("orders.page.List");
        Assert.Contains("orders.page.Edit", Strings(list["addresses"]));
        Assert.Contains("app.page.Default", Strings(list["addresses"]));

        Assert.Contains("app.page.Default", Strings(Unit("orders.page.Edit")["addresses"]));
    }

    [Fact]
    public void A_page_uses_its_master_its_item_type_and_the_services_its_code_behind_names()
    {
        var list = Unit("orders.page.List");

        Assert.Contains("table.OrderHeader", Strings(list["uses"]));
        Assert.Contains("services.class.IOrderService", Strings(list["uses"]));
        Assert.Equal(["Orders: IOrderService"], Strings(list["facts"]!["injected"]));
        Assert.Equal(["src/Shop/Orders/List.aspx.cs", "src/Shop/Orders/List.aspx.designer.cs"], Strings(list["facts"]!["parts"]));
        Assert.Equal(["/Content/<%#:Item.Picture%>"], Strings(list["facts"]!["dynamic_addresses"]));
    }

    [Fact]
    public void A_pages_validators_and_handlers_are_facts_and_a_handler_without_a_method_is_a_warning()
    {
        var edit = Unit("orders.page.Edit");

        var validator = edit["facts"]!["validators"]![0]!;
        Assert.Equal("Customer", validator["ControlToValidate"]!.GetValue<string>());
        Assert.Equal("A customer is needed.", validator["ErrorMessage"]!.GetValue<string>());
        Assert.Equal(2, edit["facts"]!["handlers"]!.AsArray().Count);
        Assert.Contains(Warnings, warning => warning.Contains("Archive_Click is not a method", StringComparison.Ordinal));
        Assert.Contains(Warnings, warning => warning.Contains("the route NoSuchRoute is not among the routes read", StringComparison.Ordinal));
    }

    [Fact]
    public void A_master_uses_its_registered_control_bundles_and_named_scripts_and_ignores_a_commented_link()
    {
        var master = Unit("app.master.Site");
        var uses = Strings(master["uses"]);

        Assert.Contains("app.control.Banner", uses);
        Assert.Contains("bundles.bundle.bundles.app", uses);
        Assert.Contains("content.bundle.Content.css", uses);
        Assert.Contains("app.static.favicon.ico", uses);
        Assert.Contains("scripts.static.Scripts.app.js", uses);
        Assert.Contains("scripts.static.Scripts.jquery-3.3.1.js", uses);
        Assert.Equal(["scripts.static.Scripts.jquery-3.3.1.js"], Strings(master["facts"]!["by_name"]));
        Assert.Equal(["MainContent"], Strings(master["facts"]!["placeholders"]));
        Assert.DoesNotContain(Warnings, warning => warning.Contains("Gone.aspx", StringComparison.Ordinal));
        Assert.Contains("content.static.Content.logo.png", Strings(Unit("app.control.Banner")["uses"]));
    }

    [Fact]
    public void A_table_has_its_columns_in_the_one_shape_and_uses_only_the_tables_its_keys_point_to()
    {
        var order = Unit("table.OrderHeader");
        var columns = order["facts"]!["columns"]!.AsArray().ToDictionary(column => column!["name"]!.GetValue<string>(), column => column!);

        Assert.Equal(["table.Status"], Strings(order["uses"]));
        Assert.Equal("db", order["namespace"]!.GetValue<string>());
        Assert.True(columns["Id"]["key"]!.GetValue<bool>());
        Assert.Equal("None", columns["Id"]["generated"]!.GetValue<string>());
        Assert.False(columns["Customer"]["nullable"]!.GetValue<bool>());
        Assert.Equal("80", columns["Customer"]["max_length"]!.GetValue<string>());
        Assert.Equal("none.png", columns["Picture"]["app_default"]!.GetValue<string>());
        Assert.Equal("Status.Id", columns["StatusId"]["refers"]!.GetValue<string>());
        Assert.True(columns["StatusId"]["nullable"]!.GetValue<bool>());
        Assert.Equal(["Range(0, 1000)"], Strings(columns["Total"]["validation"]));
        Assert.False(columns.ContainsKey("Note"));
        Assert.Equal(["Note"], Strings(order["facts"]!["ignored"]));

        var status = Unit("table.Status")["facts"]!["columns"]!.AsArray();
        Assert.Equal("20", status.Single(column => column!["name"]!.GetValue<string>() == "Name")!["max_length"]!.GetValue<string>());
        Assert.Equal("Identity (Entity Framework's convention)", status.Single(column => column!["name"]!.GetValue<string>() == "Id")!["generated"]!.GetValue<string>());
        Assert.Contains(Warnings, warning => warning.Contains("the table of Status has no name in the code", StringComparison.Ordinal));
    }

    [Fact]
    public void Code_uses_a_sequence_by_its_SQL_a_file_by_its_path_and_the_configuration_by_its_keys()
    {
        var service = Unit("services.class.OrderService");
        var uses = Strings(service["uses"]);

        Assert.Equal(1, Unit("sequence.order_hilo")["line"]!.GetValue<int>());
        Assert.Equal("10", Unit("sequence.order_hilo")["facts"]!["increment"]!.GetValue<string>());
        Assert.Contains("sequence.order_hilo", Strings(service["facts"]!["by_sql"]));
        Assert.Contains("sequence.order_hilo", Strings(service["facts"]!["by_path"]));
        Assert.Contains("app.config.Web.config", uses);
        Assert.Contains("app.config.Web.config", Strings(Unit("models.class.ShopContext")["uses"]));
        Assert.Contains("services.class.IOrderService", uses);
    }

    [Fact]
    public void A_connection_string_is_named_and_never_copied()
    {
        var config = Unit("app.config.Web.config");

        Assert.DoesNotContain("ShopSecretName", Inventory.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal("ShopContext", config["facts"]!["connection_strings"]![0]!["name"]!.GetValue<string>());
        Assert.Equal(["src/Shop/Web.Release.config"], Strings(config["facts"]!["transforms"]));
    }

    [Fact]
    public void A_bundle_answers_at_its_path_and_uses_the_files_it_includes_and_its_maker_uses_it()
    {
        var bundle = Unit("bundles.bundle.bundles.app");

        Assert.Equal(["/bundles/app"], Strings(bundle["at"]));
        Assert.Equal(["scripts.static.Scripts.app.js", "scripts.static.Scripts.lib-1.0.js"], Strings(bundle["uses"]));
        var maker = Unit("app.class.BundleConfig");
        Assert.Contains("bundles.bundle.bundles.app", Strings(maker["uses"]));
        Assert.DoesNotContain("bundles.bundle.bundles.app", Strings(maker["addresses"]));
    }

    [Fact]
    public void A_file_IIS_serves_is_a_static_unit_and_one_it_does_not_is_a_warning()
    {
        Assert.Equal(["/Data/prices.dat"], Strings(Unit("data.static.Data.prices.dat")["at"]));
        Assert.Contains("src/Shop/Scripts/notes.md: IIS does not serve it and the reader reads nothing in it; no unit", Warnings);
        Assert.Contains("src/Shop/App_Data/orders.csv: IIS does not serve it and the reader reads nothing in it; no unit", Warnings);
        Assert.DoesNotContain(Ids(), id => id.Contains("Web.Release", StringComparison.Ordinal) || id.Contains("packages", StringComparison.Ordinal));
    }

    [Fact]
    public void What_is_no_unit_is_named_in_a_warning()
    {
        Assert.Contains("README.md: outside the web project, not read", Warnings);
        Assert.Contains("src/Shop/Properties/AssemblyInfo.cs: no type declared, only the assembly's attributes; no unit", Warnings);
        Assert.Contains(Warnings, warning => warning.StartsWith("src/Shop/App_Start/RouteConfig.cs:11: MapRoute is a route of MVC or Web API", StringComparison.Ordinal));
        Assert.Equal("v4.7.2", Inventory["facts"]!["project"]!["target_framework"]!.GetValue<string>());
        Assert.Equal("src/Shop", Inventory["facts"]!["web_project"]!.GetValue<string>());
    }

    [Fact]
    public void Global_asax_is_the_application_and_uses_what_it_starts()
    {
        var global = Unit("app.application.Global");

        Assert.Empty(Strings(global["at"]));
        Assert.Contains("app.class.RouteConfig", Strings(global["uses"]));
        Assert.Equal(["Application_Start"], Strings(global["facts"]!["events"]));
    }
}
