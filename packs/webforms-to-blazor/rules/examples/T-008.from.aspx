<%-- Cut from source/src/eShopLegacyWebForms/Default.aspx (task 12.15). --%>
            <a runat="server" href="<%$RouteUrl:RouteName=CreateProductRoute%>" data-testid="create-link" class="btn esh-button esh-button-primary">
                Create New
            </a>
<%-- ... --%>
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
<%-- ... --%>
                <nav>
                    <asp:HyperLink ID="PaginationPrevious" runat="server" data-testid="previous-link" CssClass="esh-pager-item esh-pager-item--navigable">
                        Previous
                    </asp:HyperLink>

                    <span class="esh-pager-item" data-testid="pager-info">Showing <%: Model.ItemsPerPage%> of <%: Model.TotalItems%> products - Page <%: (Model.ActualPage + 1)%> - <%: Model.TotalPages%>
                    </span>

                    <asp:HyperLink ID="PaginationNext" runat="server" data-testid="next-link" CssClass="esh-pager-item esh-pager-item--navigable">
                        Next
                    </asp:HyperLink>
                </nav>
