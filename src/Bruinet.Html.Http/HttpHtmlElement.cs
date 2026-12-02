using System.Drawing;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Bruinet.Core;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;
using IHtmlElement = Bruinet.Html.Interfaces.IHtmlElement;

namespace Bruinet.Html.Http;

// One element of the page that is open. A page load replaces the document, so an element of the page before is stale.
internal sealed class HttpHtmlElement : IHtmlElement
{
    private static readonly string[] Handlers = ["onclick", "onmousedown", "onmouseup"];

    private readonly HttpTestContext _context;
    private readonly IElement _node;
    private readonly Locator? _locator;

    internal HttpHtmlElement(HttpTestContext context, IElement node, Locator? locator)
    {
        _context = context;
        _node = node;
        _locator = locator;
    }

    private IElement Node => ReferenceEquals(_node.Owner, _context.Document) ? _node : throw new StaleElementException(_locator);

    public string InstanceKey => KeyOf(Node);

    public bool Visible
    {
        get
        {
            var start = Node;
            if (start is IHtmlInputElement { Type: "hidden" })
            {
                return false;
            }

            for (var node = start; node is not null; node = node.ParentElement)
            {
                if (node.HasAttribute("hidden") || HidesItself(node.GetAttribute("style"))
                    || node is IHtmlDialogElement && !node.HasAttribute("open")
                    || node.ParentElement is { LocalName: "details" } fold && !fold.HasAttribute("open") && node.LocalName != "summary")
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Enabled => !Disabled(Node);

    public bool Selected => Node is IHtmlOptionElement option ? option.IsSelected : Node.HasAttribute("selected");

    public string? Text => HttpLocators.Normalize(ShownText(Node));

    public string? TagName => Node.LocalName;

    public Point Location => throw Needs(nameof(Location));

    public Size Size => throw Needs(nameof(Size));

    public Rectangle Rect => throw Needs(nameof(Rect));

    public string? GetAttribute(string name) => Node.GetAttribute(name);

    public string? GetDomAttribute(string attributeName) => Node.GetAttribute(attributeName);

    public string? GetDomProperty(string propertyName) => propertyName switch
    {
        "value" => InputValue,
        "checked" => IsChecked ? "true" : "false",
        "disabled" => Enabled ? "false" : "true",
        "textContent" or "innerText" => Text,
        _ => Node.GetAttribute(propertyName),
    };

    public string? GetCssValue(string propertyName) => throw Needs(nameof(GetCssValue));

    public string InnerHtml => Node.InnerHtml;

    public string OuterHtml => Node.OuterHtml;

    public bool IsChecked => Node is IHtmlInputElement input
        ? input.IsChecked
        : Node.HasAttribute("checked") || string.Equals(Node.GetAttribute("aria-checked"), "true", StringComparison.OrdinalIgnoreCase);

    public string InputValue => Node switch
    {
        IHtmlInputElement input => input.Value ?? string.Empty,
        IHtmlTextAreaElement area => area.Value ?? string.Empty,
        IHtmlSelectElement select => select.Value ?? string.Empty,
        var other => other.GetAttribute("value") ?? string.Empty,
    };

    // A browser's click without script: a link is followed, a submit button sends its form, a check box or radio
    // button changes, a label goes to its control. What only a handler could answer needs a browser.
    public void Click()
    {
        var node = Node;
        RefuseDisabled(node, nameof(Click));
        if (node is IHtmlLabelElement { Control: { } labelled })
        {
            new HttpHtmlElement(_context, labelled, _locator).Click();
            return;
        }

        for (var around = node; around is not null; around = around.ParentElement)
        {
            if (Handlers.Any(around.HasAttribute))
            {
                throw new NeedsBrowserException($"Click on <{around.LocalName}> runs a script ({Handlers.First(around.HasAttribute)}), which only a browser does. Run this test on the browser head.");
            }
        }

        switch (node)
        {
            case IHtmlInputElement { Type: "checkbox" } box:
                box.IsChecked = !box.IsChecked;
                return;
            case IHtmlInputElement { Type: "radio" } radio:
                CheckRadio(radio);
                return;
            case IHtmlInputElement { Type: "submit" or "image" } or IHtmlButtonElement { Type: "submit" or "" or null }:
                if (((AngleSharp.Html.Dom.IHtmlElement)node).Closest("form") is IHtmlFormElement form)
                {
                    RefuseScriptedForm(form);
                    _context.Submit(form, (AngleSharp.Html.Dom.IHtmlElement)node);
                }

                return;
            case IHtmlInputElement { Type: "reset" } or IHtmlButtonElement { Type: "reset" }:
                (node.Closest("form") as IHtmlFormElement)?.Reset();
                return;
        }

        if (node.Closest("a[href], area[href]") is { } link)
        {
            var href = link.GetAttribute("href") ?? string.Empty;
            if (href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                throw new NeedsBrowserException("Click on a link whose address is a script needs a browser. Run this test on the browser head.");
            }

            // A place on the same page: nothing to load.
            if (!href.StartsWith('#'))
            {
                _context.Follow(new Uri(new Uri(_context.CurrentUrl), href).AbsoluteUri);
            }

            return;
        }

        if (node.Closest("summary") is { ParentElement: { LocalName: "details" } fold })
        {
            if (!fold.HasAttribute("open"))
            {
                fold.SetAttribute("open", string.Empty);
            }
            else
            {
                fold.RemoveAttribute("open");
            }

            return;
        }

        throw new NeedsBrowserException($"Click on <{node.LocalName}> does nothing without script: it is no link, button or form control. Run this test on the browser head.");
    }

    public void ClickAt(double x, double y) => throw Needs(nameof(ClickAt));

    public void SendKeys(string text, TextInputMethod method = TextInputMethod.Keys) => SetValue(InputValue + text);

    public void PressKey(string key)
    {
        var node = Node;
        if (key is "Enter" && node is IHtmlInputElement && node.Closest("form") is IHtmlFormElement form)
        {
            RefuseScriptedForm(form);
            _context.Submit(form, FirstSubmitter(form));
            return;
        }

        throw new NeedsBrowserException($"PressKey(\"{key}\") needs a browser: without script a key does nothing but Enter in a form's field. Run this test on the browser head.");
    }

    public void Clear() => SetValue(string.Empty);

    public void DoubleClick() => throw Needs(nameof(DoubleClick));

    public void RightClick() => throw Needs(nameof(RightClick));

    public void Hover() => throw Needs(nameof(Hover));

    public void LongPress(int durationMs = 1000) => throw Needs(nameof(LongPress));

    // Nothing is laid out, so everything is in view.
    public void ScrollIntoView(int timeoutMs) => _ = Node;

    public void Swipe(int startX, int startY, int endX, int endY, int durationMs = 500) => throw Needs(nameof(Swipe));

    public void Submit()
    {
        var node = Node;
        if ((node as IHtmlFormElement ?? node.Closest("form")) is IHtmlFormElement form)
        {
            RefuseScriptedForm(form);
            _context.Submit(form, node is IHtmlFormElement ? FirstSubmitter(form) : (node as AngleSharp.Html.Dom.IHtmlElement is { } own && IsSubmitter(own) ? own : FirstSubmitter(form)));
        }
    }

    public void Fill(string value) => SetValue(value);

    public void SelectOption(string value) => SelectOption([value]);

    public void SelectOption(string[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var node = Node;
        RefuseDisabled(node, nameof(SelectOption));
        if (node is not IHtmlSelectElement select)
        {
            throw new InvalidOperationException($"SelectOption needs a <select>; this is <{node.LocalName}>.");
        }

        var wanted = new List<IHtmlOptionElement>();
        foreach (var value in values)
        {
            wanted.Add(select.Options.FirstOrDefault(option => option.Value == value)
                ?? select.Options.FirstOrDefault(option => HttpLocators.Normalize(option.Text) == HttpLocators.Normalize(value))
                ?? throw new InvalidOperationException($"The <select> has no option '{value}'. It has: {string.Join(", ", select.Options.Select(option => option.Value))}."));
        }

        foreach (var option in select.Options)
        {
            option.IsSelected = wanted.Contains(option);
        }
    }

    public void Check() => SetChecked(true);

    public void Uncheck() => SetChecked(false);

    // Nothing has the focus without a browser, and nothing listens for it.
    public void Focus() => _ = Node;

    public void Blur() => _ = Node;

    public void Evaluate(string expression) => throw Needs(nameof(Evaluate));

    public T Evaluate<T>(string expression) => throw Needs(nameof(Evaluate));

    public IHtmlElement? TryFindElement(Locator locator) => FindElements(locator).FirstOrDefault();

    public IReadOnlyList<IHtmlElement> FindElements(Locator locator)
    {
        ArgumentNullException.ThrowIfNull(locator);
        var node = Node;
        return HttpLocators.FindAll(css => Within(node, css), locator)
            .Select(found => (IHtmlElement)new HttpHtmlElement(_context, found, locator))
            .ToList();
    }

    public IHtmlElement? TryGetFrameDocument() => throw Needs(nameof(TryGetFrameDocument));

    // ":scope" is the element itself, as in a browser; AngleSharp's own :scope is the document's root.
    private static IEnumerable<IElement> Within(IElement node, string css)
        => css.Trim() == ":scope" ? [node] : node.QuerySelectorAll(css);

    private static NeedsBrowserException Needs(string member)
        => new($"'{member}' needs a browser: the plain HTML head has no layout, style sheets or script. Run this test on the browser head.");

    private static string ShownText(INode node)
    {
        if (node is IElement element
            && (element.HasAttribute("hidden") || HidesItself(element.GetAttribute("style")) || element.LocalName is "script" or "style" or "template" or "head"))
        {
            return string.Empty;
        }

        return node.NodeType == NodeType.Text
            ? node.TextContent
            : string.Concat(node.ChildNodes.Select(ShownText));
    }

    private static bool HidesItself(string? style)
        => style is not null && style.Replace(" ", string.Empty, StringComparison.Ordinal).Contains("display:none", StringComparison.OrdinalIgnoreCase);

    private static bool Disabled(IElement node)
    {
        if (node.HasAttribute("disabled"))
        {
            return true;
        }

        for (var around = node.ParentElement; around is not null; around = around.ParentElement)
        {
            if (around.LocalName == "fieldset" && around.HasAttribute("disabled"))
            {
                return true;
            }
        }

        return false;
    }

    private void RefuseDisabled(IElement node, string action)
    {
        if (Disabled(node))
        {
            throw new ElementNotReadyException(Found(node), NotReadyReason.Disabled, $"{action}: the <{node.LocalName}> is disabled.");
        }
    }

    private Locator Found(IElement node) => _locator ?? Locator.ByCss(node.LocalName);

    private static void RefuseScriptedForm(IHtmlFormElement form)
    {
        if (form.HasAttribute("onsubmit"))
        {
            throw new NeedsBrowserException("The form runs a script when it is sent (onsubmit), which only a browser does. Run this test on the browser head.");
        }
    }

    private static bool IsSubmitter(AngleSharp.Html.Dom.IHtmlElement node)
        => node is IHtmlInputElement { Type: "submit" or "image" } or IHtmlButtonElement { Type: "submit" or "" or null };

    private static AngleSharp.Html.Dom.IHtmlElement? FirstSubmitter(IHtmlFormElement form)
        => form.Elements.OfType<AngleSharp.Html.Dom.IHtmlElement>().FirstOrDefault(element => IsSubmitter(element) && !Disabled(element));

    private static void CheckRadio(IHtmlInputElement radio)
    {
        var scope = (INode?)radio.Closest("form") ?? radio.Owner;
        if (radio.Name is { Length: > 0 } name && scope is IParentNode group)
        {
            foreach (var other in group.QuerySelectorAll("input[type=radio]").OfType<IHtmlInputElement>().Where(other => other.Name == name))
            {
                other.IsChecked = false;
            }
        }

        radio.IsChecked = true;
    }

    // The path from the root by element index.
    private static string KeyOf(IElement node)
    {
        var path = new List<int>();
        for (var at = node; at.ParentElement is { } parent; at = parent)
        {
            path.Add(parent.Children.Index(at));
        }

        path.Reverse();
        return string.Join('/', path);
    }

    private void SetChecked(bool value)
    {
        var node = Node;
        RefuseDisabled(node, value ? nameof(Check) : nameof(Uncheck));
        switch (node)
        {
            case IHtmlInputElement { Type: "radio" } radio when value:
                CheckRadio(radio);
                break;
            case IHtmlInputElement { Type: "checkbox" or "radio" } box:
                box.IsChecked = value;
                break;
            default:
                throw new InvalidOperationException($"Check and Uncheck need a check box or a radio button; this is <{node.LocalName}>.");
        }
    }

    private void SetValue(string value)
    {
        var node = Node;
        RefuseDisabled(node, "Enter text");
        if (node.HasAttribute("readonly"))
        {
            throw new ElementNotReadyException(Found(node), NotReadyReason.Other, $"Enter text: the <{node.LocalName}> is read-only.");
        }

        switch (node)
        {
            case IHtmlInputElement input:
                input.Value = value;
                break;
            case IHtmlTextAreaElement area:
                area.Value = value;
                break;
            default:
                throw new InvalidOperationException($"Text goes into an <input> or a <textarea>; this is <{node.LocalName}>.");
        }
    }
}
