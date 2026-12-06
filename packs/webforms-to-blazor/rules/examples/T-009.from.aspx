<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Delete.aspx (task 12.23). The page is inside the form of
     Site.Master (`<form runat="server">`), which posts back to the page's own address. --%>
                <dd class="text-right esh-button-actions">
                    <a runat="server" href="~" data-testid="cancel-link" class="btn esh-button esh-button-secondary">[ Cancel ]
                    </a>
                    <asp:Button CssClass="btn esh-button esh-button-primary" runat="server" data-testid="delete-button" Text="[ Delete ]" OnClick="Delete_Click" />
                </dd>
