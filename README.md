# Shop Cart

[Türkçe](README.tr.md)

A shared shopping list for two people. One person can add items from home while the other checks them off at the store.

The browser preview uses Blazor, an ASP.NET Core API, and SQLite. The repository also includes a .NET MAUI Hybrid target for Android. The APK build and two-device Android test are still pending.

## Quick start

With the .NET 10 SDK installed, run this from the repository root.

```sh
dotnet run --project Frontend
```

Open the [local preview](http://127.0.0.1:5187/). Create a list under **Lists**, then enter its invite code in a second browser session under **Join with an invite code**. Add an item in one session and mark it as purchased in the other. The open list refreshes about every two seconds.

On the first run, the app creates a local SQLite database and a sample list with invite code `EV2026`. An item name is enough to add a product. Use **Item details** to record weight or quantity, unit, brand, or a shopping note.

## Removal and connection recovery

Use **×** to remove an item. **Undo** restores the last removed item for 10 seconds, including its details and purchase status.

When the API is unreachable, item changes wait in a queue and retry when the API comes back. Repeating an add request with the same item ID produces one database record. The browser preview keeps the queue in its tab session. If the browser loses its connection to the Blazor server, it waits to reconnect before accepting new changes.

## Android development

With the MAUI Android workload, Android SDK, and JDK installed, build the debug APK with `dotnet build Frontend -p:NativeAndroid=true -c Debug`. Keep the local server running on port 5187 and forward that port for each emulator or USB-connected device.

```powershell
adb devices
adb -s DEVICE_ID reverse tcp:5187 tcp:5187
```

Install the debug APK on both devices. Create a list on one and join on the other. To test reconnecting, temporarily remove the port forwarding on one device, add an item, and restore forwarding. Check that the item appears once on the other device.

## Verified in the browser

- Joining by invite code and sharing item changes across two browser sessions.
- Keeping item details after a refresh, removal, and undo.
- Keeping a queued item through an API outage and saving it once when the connection returns.
