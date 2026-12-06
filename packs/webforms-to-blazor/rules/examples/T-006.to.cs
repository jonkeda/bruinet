// Cut from target/src/Eshop.Web/EshopApp.cs, Pipeline (task 12.22).
        // The old app's `globalization` in Web.config: en-US for every request, with this machine's settings for it (TGT.R9).
        var culture = new CultureInfo("en-US");
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new(culture),
            SupportedCultures = [culture],
            SupportedUICultures = [culture],
            RequestCultureProviders = [],
        });
