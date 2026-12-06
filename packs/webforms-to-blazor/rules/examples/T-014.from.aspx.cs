// Cut from source/src/eShopLegacyWebForms/Catalog/Edit.aspx.cs (task 12.25): the handler reads the read-only text box's
// Text, which on a post is its view state's, not the posted value, and the item's id from the route.
        protected void Save_Click(object sender, EventArgs e)
        {
            if (this.ModelState.IsValid)
            {
                var catalogItem = new CatalogItem
                {
                    Id = Convert.ToInt32(Page.RouteData.Values["id"]),
                    // ...
                    PictureFileName = PictureFileName.Text,
                    // ...
                };
                CatalogService.UpdateCatalogItem(catalogItem);

                Response.Redirect("~");
            }
        }
