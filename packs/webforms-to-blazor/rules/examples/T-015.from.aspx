<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Edit.aspx (task 12.25): a text box and a list of the form, each bound
     from the item in Page_Load. --%>
                <div class="form-group">
                    <label class="control-label col-md-4">Brand</label>
                    <div class="col-md-8">
                        <asp:DropDownList ID="BrandDropDownList" runat="server" data-testid="brand-select"
                            ItemType="eShopLegacyWebForms.Models.CatalogBrand"
                            DataTextField="Brand"
                            DataValueField="Id"
                            CssClass="form-control">
                        </asp:DropDownList>
                    </div>
                </div>
<%-- ... --%>
                <div class="form-group">
                    <label class="control-label col-md-4">Price</label>
                    <div class="col-md-8">
                        <asp:TextBox ID="Price" runat="server" data-testid="price-input" CssClass="form-control" Text='<%#product.Price%>'></asp:TextBox>
<%-- ... --%>
                <div class="form-group">
                    <label class="control-label col-md-4">Stock</label>
                    <div class="col-md-8">
                        <asp:TextBox ID="Stock" runat="server" data-testid="stock-input" CssClass="form-control" Text='<%#product.AvailableStock%>'></asp:TextBox>
