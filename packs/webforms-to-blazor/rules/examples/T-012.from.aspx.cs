// Cut from source/src/eShopLegacyWebForms/Catalog/Create.aspx.cs (task 12.24): its select method, and its value read.
        public IEnumerable<CatalogBrand> GetBrands()
        {
            return CatalogService.GetCatalogBrands();
        }

// ...
                    CatalogBrandId = int.Parse(Brand.SelectedValue),
