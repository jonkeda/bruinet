# AD-058: The Proxy Is Every Pack's, And A Pack Gives The Form Of Its Addresses

Changed by AD-059: the proxy is `bruinet migrate proxy`, and a pack's form is `proxy/form.json`.

**Decided:** the proxy in front of a migration's two apps is one, in `packs/_shared/proxy`, for every pair of
technologies. It knows no technology's way of writing an address. The old technology's pack gives it that, in
`proxy/patterns.py`: a function `pattern(address)` that turns an address of the route table, written as the old
app's route writes it, into the pattern a path is matched with, and with it whether the case counts. Without one an
address is matched as it is written. What holds for any app stays in the proxy: an address is matched as an app
will read it (escapes decoded, a run of slashes one), and `/_bruinet` is never passed on, in any case.

`packs/_shared` holds what a second pack needed from a first. A part moves there when that happens, not before.

**Why:** a switch must not be walked around by writing the same address another way, and which ways are the same
is the old app's: Flask matches by case, IIS and ASP.NET without. A proxy that held both forms would hold every
pack's knowledge and grow with each; a proxy per pack would copy the parts that are the same for all. The
`/_bruinet` check ignores case for every pack, since one app that matches without case would otherwise take
`/_BRUINET` as its bridge's path.

**Ruled out:** a form of address in the proxy itself; a copy of the proxy in a pack; a pack whose apps match
without regard to case giving a form that matches by case; a part in `packs/_shared` that one pack alone uses.

**Broken when:** the proxy's test `test_nothing_in_the_proxy_names_an_example_or_a_packs_form` fails; a pack's
`proxy/tests` no longer shows a switched row taking the same address in another case or with an escape (the Web
Forms pack's `test_a_switch_is_not_walked_around_by_the_case_or_an_escape`); `PackTests` does not run a pack's
form tests.

The move and its challenges:
[eShop's challenges to task 12.13](https://github.com/jonkeda/Python2Rust/blob/main/examples/eshop/.migration/040-log/052-ChallengesToTheProxy.md).
