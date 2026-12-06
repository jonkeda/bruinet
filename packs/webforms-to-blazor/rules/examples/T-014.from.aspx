<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Edit.aspx (task 12.25): the picture name, a read-only text box with a
     tooltip, bound from the item. The page is inside the form of Site.Master (`<form runat="server">`). --%>
                <div class="form-group">
                    <label class="control-label col-md-4">Picture name</label>
                    <div class="col-md-8">
                        <asp:TextBox ID="PictureFileName" runat="server" data-testid="picture-input" ReadOnly="true" ToolTip="Not allowed for edition"
                            CssClass="form-control" Text='<%#product.PictureFileName%>'></asp:TextBox>
                    </div>
                </div>
