<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Details.aspx (task 12.22). --%>
                <dt>Name
                </dt>

                <dd>
                    <asp:Label runat="server" data-testid="name" Text='<%#product.Name%>' />
                    <asp:Label CssClass="esh-price" runat="server" data-testid="price" Text='<%#product.Price%>' />
