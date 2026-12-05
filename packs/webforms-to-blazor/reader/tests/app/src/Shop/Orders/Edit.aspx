<%@ Page Title="Edit" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Edit.aspx.cs" Inherits="Shop.Orders.Edit" %>
<asp:Content ContentPlaceHolderID="MainContent" runat="server">
    <asp:TextBox ID="Customer" runat="server" />
    <asp:RequiredFieldValidator runat="server" ControlToValidate="Customer" ErrorMessage="A customer is needed." />
    <asp:Button ID="Save" runat="server" Text="Save" OnClick="Save_Click" />
    <asp:Button ID="Archive" runat="server" Text="Archive" OnClick="Archive_Click" />
    <a href="<%$RouteUrl:RouteName=NoSuchRoute%>">Nowhere</a>
</asp:Content>
