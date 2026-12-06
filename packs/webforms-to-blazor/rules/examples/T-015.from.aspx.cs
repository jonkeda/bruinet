// Cut from source/src/eShopLegacyWebForms/Catalog/Edit.aspx.cs (task 12.25): the form bound from the item only on the
// page's first answer; on a post each control keeps its view state's or the post's value.
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!Page.IsPostBack)
            {

                var productId = Convert.ToInt32(Page.RouteData.Values["id"]);
                _log.Info($"Now loading... /Catalog/Edit.aspx?id={productId}");
                product = CatalogService.FindCatalogItem(productId);

                BrandDropDownList.DataSource = CatalogService.GetCatalogBrands();
                BrandDropDownList.SelectedValue = product.CatalogBrandId.ToString();

                TypeDropDownList.DataSource = CatalogService.GetCatalogTypes();
                TypeDropDownList.SelectedValue = product.CatalogTypeId.ToString();

                this.DataBind();
            }
        }
