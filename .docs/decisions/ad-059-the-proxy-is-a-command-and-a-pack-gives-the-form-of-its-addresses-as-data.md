# AD-059: The Proxy Is A Command Of Bruinet, And A Pack Gives The Form Of Its Addresses As Data

**Decided:** the proxy in front of a migration's two apps is `bruinet migrate proxy`, in .NET, one
for every pair of technologies. This changes AD-058 in two points and keeps the rest. It is no
longer `packs/_shared/proxy/proxy.py`; and a pack gives the form of its addresses in
`proxy/form.json`, data the proxy reads, not code it loads. A form says: the parameter's two
delimiters; the separator between name and kind, and on which side the kind is written; the kinds
that are digits; the kinds, or the mark before the name, that take the rest of the path; the kinds
that are one part of the path; and whether the case counts. An address the form cannot read (a kind
it does not name, an optional or default value, a constraint) is refused with its line, and the
table is then one that cannot be read. What holds for any app stays in the proxy: an address is
matched as an app will read it, from the request's raw target (escapes decoded, a run of slashes
one); `/_bruinet` is never passed on, in any case; the table is read again when it changes; the
answer says `X-Migration-App` and `X-Migration-Route`; a `*` row is asked last. The proxy's tests
start it by its command line and ask it over a socket.

**Why:** Bruinet is .NET (AD-060). A .NET proxy that loaded a pack's code would make each pack ship
a library built against it, and the two forms seen differ only in values. An address the form
cannot read used to fall silently to "one part of the path"; a switch must not be walked around by
an address the proxy reads as something else. Tests from outside held the Python proxy and hold
the .NET one with the same bodies, so they are the proxy's specification.

**Ruled out:** the proxy loading a pack's code, in any language; a form in the proxy itself, or the
route parser of a framework that is not the old app's; a form read from prose such as `AGENTS.md`;
an address the form cannot read matched as one part; a test of the proxy that calls it in its own
process for what can be asked over HTTP; a second proxy beside it.

**Broken when:** a test that starts the proxy by its command line fails; a `form.json` with a key
the reader does not know is not refused; the Web Forms pack's test that a switch is not walked
around by the case or an escape lets the request reach the app switched away from; an address with
a kind its form does not name is not refused; a file named `proxy.py` or `patterns.py` exists under
`packs/`; a test of the proxy or a form is marked `[PythonFact]`.

The move and its challenges:
[eShop's challenges to the move of Bruinet's Python to .NET](https://github.com/jonkeda/Python2Rust/blob/main/examples/eshop/.migration/040-log/063-ChallengesToTheMoveToDotNet.md).
