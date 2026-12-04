# Architecture audit

| Boundary | Implementation | Remaining work |
|---|---|---|
| Domain and scheduling | Core stores typed identities and snapshots. Simulation owns transactions, calendar progression, and repeat seasons. | Verify greater world density and competing campaigns beyond the pilot. |
| Presentation | The Godot client selects an observer and maps projected state to native Controls. The campaign shell and localization are shared. | Split the large MainScene by workspace ownership when adding custom screen compositions. |
| Information ownership | Relationship and archive routes project authorized observations before filtering. The printed-issue route checks the selected group again at navigation. | Audit cross-screen inference from links, personal biographies and future media. |
| Persistence | JSON snapshots have versioned optional sections. The launcher can use a validated lightweight summary. | Profile multi-decade save size, long-history retrieval and low-disk behavior. |
| Asset isolation | A source inventory and export gate protect the Godot source tree. | Audit rights, record acceptable usage and add lazy resource loading for the first approved delivery. |

## Campaign data flow

```mermaid
flowchart LR
    Client["Godot controls"] --> Commands["Campaign commands and previews"]
    Commands --> Engine["Simulation and calendar"]
    Engine --> State["Typed world state"]
    State --> Views["Observer-specific dossiers and records"]
    Views --> Client
    State --> Save["Versioned JSON or gzip slot"]
    Save --> State
    Kit["Production Kit inventory"] --> Review["Asset review gate"]
    Review --> Package["Approved game exports"]
    Client --> Package
```

Financial and historical records belong to the simulation. The client presents authorized views and sends commands. The export path validates approved files independently of the save format.

The save compatibility notes identify retained legacy formats and the current versioned extension. [Save notes](../qa/SAVE_COMPATIBILITY.md)
