<%@ Page Title="Home" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Shop._Default" %>
<asp:Content ContentPlaceHolderID="MainContent" runat="server">
    <a runat="server" href="<%$RouteUrl:RouteName=OrderListRoute%>">Orders</a>
    <a href="Orders/List.aspx">Orders, by its file</a>
</asp:Content>
