## What this changes and why

## How it was tested

- [ ] `dotnet test Tests~/Unit` passes, including its coverage threshold
- [ ] The EditMode and PlayMode tests in `Tests~/UnityProject` pass
- [ ] A new behavior has a test that fails without this change

## Checklist

- [ ] Every new public type and member has an XML doc comment, and there are no other comments
- [ ] `README.md` describes any change a game developer can see
- [ ] `CHANGELOG.md` has a line under `[Unreleased]`, and `package.json` keeps its version
- [ ] No `throw`, `Task.Run`, `Task.Delay`, `Thread`, `ThreadPool` or `HttpClient` in `Runtime/`
- [ ] Every new file and folder under `Runtime/` or `Samples~/` has a `.meta` file
