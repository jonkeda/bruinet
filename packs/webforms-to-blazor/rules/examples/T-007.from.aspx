<%-- Cut from source/src/eShopLegacyWebForms/Default.aspx (task 12.15). --%>
        <asp:ListView ID="productList" ItemPlaceholderID="itemPlaceHolder" runat="server" ItemType="eShopLegacyWebForms.Models.CatalogItem">
            <EmptyDataTemplate>
                <table>
                    <tr>
                        <td data-testid="empty">No data was returned.</td>
                    </tr>
                </table>
            </EmptyDataTemplate>
            <LayoutTemplate>
                <table class="table">
                    <thead>
                        <tr class="esh-table-header">
                            <th></th>
                            <th>Name
                            </th>
                            <th>Description
                            </th>
                            <th>Brand
                            </th>
                            <th>Type
                            </th>
                            <th>Price
                            </th>
                            <th>Picture name
                            </th>
                            <th>Stock
                            </th>
                            <th>Restock
                            </th>
                            <th>Max stock
                            </th>
                        </tr>
                    </thead>
                    <tbody>
                        <asp:PlaceHolder runat="server" ID="itemPlaceHolder"></asp:PlaceHolder>
                    </tbody>
                </table>
            </LayoutTemplate>
            <ItemTemplate>
                <tr data-testid="product-row">
                    <td>
                        <image class="esh-thumbnail" src='/Pics/<%#:Item.PictureFileName%>' />
                        </a>
                    </td>
                    <td>
                        <p data-testid="product-name">
                            <%#:Item.Name%>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-description">
                            <%#:Item.Description%>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-brand">
                            <%#:Item.CatalogBrand.Brand%>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-type">
                            <%#:Item.CatalogType.Type%>
                        </p>
                    </td>
                    <td>
                        <p>
                            <span class="esh-price" data-testid="product-price"><%#:Item.Price%></span>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-picture">
                            <%#:Item.PictureFileName%>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-stock">
                            <%#:Item.AvailableStock%>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-restock">
                            <%#:Item.RestockThreshold%>
                        </p>
                    </td>
                    <td>
                        <p data-testid="product-max-stock">
                            <%#:Item.MaxStockThreshold%>
                        </p>
                    </td>
                    <td>
                        <asp:HyperLink NavigateUrl='<%# GetRouteUrl("EditProductRoute", new {id =Item.Id}) %>' runat="server" CssClass="esh-table-link" data-testid="edit-link">
                            Edit
                        </asp:HyperLink>
                        |
                        <asp:HyperLink NavigateUrl='<%# GetRouteUrl("ProductDetailsRoute", new {id =Item.Id}) %>' runat="server" CssClass="esh-table-link" data-testid="details-link">
                            Details
                        </asp:HyperLink>
                        |
                        <asp:HyperLink NavigateUrl='<%# GetRouteUrl("DeleteProductRoute", new {id =Item.Id}) %>' runat="server" CssClass="esh-table-link" data-testid="delete-link">
                            Delete
                        </asp:HyperLink>
                    </td>
                </tr>
            </ItemTemplate>
        </asp:ListView>
