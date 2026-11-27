# Bruinet.Uat.Scripts

C# scripts (`.csx`) against a suite's page objects, test data and accounts: the compiler the suite runner loads to
run them, for `bruinet script` and the MCP server's `run_script` and `check_script`.

```bash
dotnet add package Bruinet.Uat.Scripts
```

**Name with it:** nothing; the `bruinet` tool brings it to the runner. Its types are Bruinet's runner protocol
(BRUINET010).

The packages come from the organisation's GitHub Packages feed; Bruinet's README says which package goes with which
app, and what each targets.
