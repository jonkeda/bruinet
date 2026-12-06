<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Create.aspx (task 12.24): a list bound to a select method. --%>
            <div class="form-group">
                <label class="control-label col-md-2">Brand</label>
                <div class="col-md-3">
                    <asp:DropDownList ID="Brand" runat="server" data-testid="brand-select"
                        SelectMethod="GetBrands"
                        ItemType="eShopLegacyWebForms.Models.CatalogBrand"
                        DataTextField="Brand"
                        DataValueField="Id"
                        CssClass="form-control">
                    </asp:DropDownList>
                </div>
            </div>
