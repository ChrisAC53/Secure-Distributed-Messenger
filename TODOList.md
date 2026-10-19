
TODO
===

+ Per-client write lock in `Server.Broadcast` instead of global clients lock
    * This may be less performant, but this is what he wants
+ Add a `--test` flag and wire to `Tests.cs`
+ Add real tests to `Tests.cs`
+ Fill in known issues in documentation
+ Correct threading model:
    * "Your `Task.Run(ReceiveAsync)` calls *are* receive tasks,
    and `async Task Main` runs on the main thread until its first `await`." -- Jeremy Brown

