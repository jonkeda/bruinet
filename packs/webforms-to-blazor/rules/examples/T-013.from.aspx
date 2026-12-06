<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Create.aspx (task 12.24): a RequiredFieldValidator and RangeValidators of
     both types, each after the text box it checks. --%>
                    <asp:TextBox ID="Name" runat="server" data-testid="name-input" CssClass="form-control"></asp:TextBox>
                    <asp:RequiredFieldValidator runat="server" ControlToValidate="Name" data-testid="name-error" Display="Dynamic"
                        CssClass="field-validation-valid text-danger" ErrorMessage="The Name field is required." />
<%-- ... --%>
                    <asp:TextBox ID="Price" runat="server" data-testid="price-input" CssClass="form-control">0.00</asp:TextBox>
                    <asp:RangeValidator runat="server" ControlToValidate="Price" data-testid="price-error" Type="Currency" CssClass="text-danger" Display="Dynamic"
                        MinimumValue="0" MaximumValue="1000000" ErrorMessage="The Price must be a positive number with maximum two decimals between 0 and 1 million." />
<%-- ... --%>
                    <asp:TextBox ID="Stock" runat="server" data-testid="stock-input" CssClass="form-control">0</asp:TextBox>
                    <asp:RangeValidator runat="server" ControlToValidate="Stock" data-testid="stock-error" Type="Integer" CssClass="text-danger" Display="Dynamic"
                        MinimumValue="0" MaximumValue="10000000" ErrorMessage="The field Stock must be between 0 and 10 million." />
                </div>
