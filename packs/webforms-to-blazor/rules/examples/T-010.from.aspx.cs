// Cut from source/src/eShopLegacyWebForms/Catalog/Delete.aspx.cs (task 12.23).
        protected void Delete_Click(object sender, EventArgs e)
        {
            CatalogService.RemoveCatalogItem(productToDelete);

            Response.Redirect("~");
        }
