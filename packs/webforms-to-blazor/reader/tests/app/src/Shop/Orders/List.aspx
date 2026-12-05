<%@ Page Title="Orders" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="List.aspx.cs" Inherits="Shop.Orders.List" %>
<asp:Content ContentPlaceHolderID="MainContent" runat="server">
    <asp:ListView ID="orders" runat="server" ItemType="Shop.Models.Order">
        <ItemTemplate>
            <img src='/Content/<%#:Item.Picture%>' />
            <asp:HyperLink NavigateUrl='<%# GetRouteUrl("EditOrderRoute", new { id = Item.Id }) %>' runat="server">Edit</asp:HyperLink>
        </ItemTemplate>
    </asp:ListView>
    <a href="../Default.aspx">Home, from a folder</a>
</asp:Content>
