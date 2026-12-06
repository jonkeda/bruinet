<%-- Cut from source/src/eShopLegacyWebForms/Catalog/Create.aspx (task 12.24): two of its six text boxes, one without text and
     one with its text in the markup. The page is inside the form of Site.Master (`<form runat="server">`). --%>
            <div class="form-group">
                <label class="control-label col-md-2">Name</label>
                <div class="col-md-3">
                    <asp:TextBox ID="Name" runat="server" data-testid="name-input" CssClass="form-control"></asp:TextBox>
<%-- ... --%>
            <div class="form-group">
                <label class="control-label col-md-2">Price</label>
                <div class="col-md-3">
                    <asp:TextBox ID="Price" runat="server" data-testid="price-input" CssClass="form-control">0.00</asp:TextBox>
