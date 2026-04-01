---
name: behaviour-inject
description: Guide for using Behaviour Inject (BInject) - a lightweight dependency injection framework for Unity3D
---

# Behaviour Inject (BInject)

BInject is a performant, lightweight dependency injection framework for Unity3D. This skill provides guidance on how to use it effectively in the project.

## Overview

BInject provides:
- Field, property, and method injection via `[Inject]` attribute
- Interface binding for abstraction
- Automatic object composition with constructor injection  
- Factories for custom object creation
- Event system without manual subscribe/unsubscribe
- Commands that react to events
- Hierarchical contexts for scene-specific dependencies

## Core Concepts

### 1. Context Setup

Create a context early in the game lifecycle (before `Injector` components awake):

```csharp
using BehaviourInject;

public class GameInitializer : MonoBehaviour
{
    void Awake()
    {
        // Create default context
        Context context = Context.Create();
        
        // Register dependencies
        context.RegisterDependency(new GameSettings());
        context.RegisterDependency(new AudioManager());
    }
}
```

### 2. Injection in MonoBehaviours

> [!CAUTION]
> **REQUIRED**: For `[Inject]` to work in any MonoBehaviour, the **Injector component MUST be attached to the same GameObject**. The Injector must also have the correct context selected in the Inspector. Without an Injector on the same GameObject, injection via `[Inject]` attribute will NOT work!

Add the `Injector` component to GameObjects that need injection. It must be placed **before** other MonoBehaviours that require dependencies in the component order.

IMPORTANT: Never use the [Inject] attribute on private, protected or internal fields, properties, or methods. BInject must be able to access the member, so apply [Inject] only to public members.

```csharp
using BehaviourInject;

public class PlayerController : MonoBehaviour
{
    // Property injection
    [Inject]
    public GameSettings Settings { get; private set; }
    
    // Field injection
    [Inject]
    private AudioManager _audio;
    
    // Method injection (recommended - most explicit)
    [Inject]
    public void Init(GameSettings settings, AudioManager audio)
    {
        // Dependencies available here
    }
}
```

### 3. Script Execution Order

For reliable injection, configure execution order:

1. **Context Creator** → First (creates and populates context)
2. **Injector** → Second (performs injection)
3. **Game Logic** → After (dependencies available)

Set in: Edit → Project Settings → Script Execution Order

## Registration Methods

### Basic Registration

```csharp
// Register instance directly
context.RegisterDependency(myInstance);

// Register instance as interface
context.RegisterDependencyAs<MyClass, IMyInterface>(myInstance);



### Type Registration (Autocomposition)

```csharp
// Register type - created lazily with constructor injection
context.RegisterType<NetworkManager>();

// Register type as interface
context.RegisterTypeAs<MockReader, IReader>();



### Factory Registration

```csharp
// Factory function (derive from existing dependency)
context.RegisterAsFunction<Connection, ConnectionConfig>(conn => conn.Config);

// Custom factory class
context.RegisterFactory<Game, GameFactory>();
```

## Autocomposition

BInject automatically creates objects using constructor injection:

```csharp
public class Connection
{
    private readonly Settings _settings;
    private readonly Logger _logger;
    
    // Constructor with [Inject] is preferred
    [Inject]
    public Connection(Settings settings, Logger logger)
    {
        _settings = settings;
        _logger = logger;
    }
    
    // Without [Inject], constructor with fewest parameters is used
    public Connection() { }
}

// Registration
context.RegisterDependency(new Settings())
       .RegisterDependency(new Logger())
       .RegisterType<Connection>(); // Auto-created with Settings and Logger
```

## The `[Create]` Attribute

Use `[Create]` to instantiate new objects instead of resolving from context:

```csharp
public class GameManager : MonoBehaviour
{
    // Creates new Connection each time, not from context
    [Create]
    public void Setup(Connection connection)
    {
        // connection is newly created, not shared
    }
    
    // Mix [Inject] and [Create]
    [Inject]
    public void Init(Settings settings, [Create] Connection connection)
    {
        // settings from context, connection newly created
    }
}
```

## IInstantiator

For runtime object creation with dependency injection:

```csharp
public class EnemySpawner : MonoBehaviour
{
    [Inject]
    private IInstantiator _instantiator;
    
    public void SpawnEnemy()
    {
        // Creates Enemy with all dependencies from context
        Enemy enemy = _instantiator.New<Enemy>();
        
        // With additional custom arguments
        var config = new EnemyConfig { Damage = 10 };
        Enemy customEnemy = _instantiator.New<Enemy>(config);
    }
}
```

## Factories

For complex creation logic:

```csharp
public class GameFactory : DependencyFactory<Game>
{
    private Connection _connection;
    
    public GameFactory(Connection connection)
    {
        _connection = connection;
    }
    
    public Game Create()
    {
        if (_connection.Connected)
            return new Game(1, "Online Game");
        return new Game(0, "Offline Game");
    }
}

// Registration
context.RegisterFactory<Game, GameFactory>();

// Usage - factory resolves automatically
public class GameLauncher : MonoBehaviour
{
    [Inject]
    public Game CurrentGame { get; set; } // Created via factory
    
    [Inject]
    public GameFactory Factory { get; set; } // Factory itself available too
}
```

## Event System

Events are dispatched through DI without manual subscription:

### Dispatching Events

```csharp
public class GameEventSender : MonoBehaviour
{
    [Inject]
    private IEventDispatcher _dispatcher;
    
    public void OnPlayerDied()
    {
        _dispatcher.DispatchEvent(new PlayerDiedEvent { PlayerId = 1 });
    }
}
```

### Receiving Events

```csharp
public class UIManager : MonoBehaviour
{
    [InjectEvent]
    public void OnPlayerDied(PlayerDiedEvent evt)
    {
        ShowGameOverScreen(evt.PlayerId);
    }
    
    // Receive interface or base type events
    [InjectEvent(Inherit = true)]
    public void OnGameEvent(IGameEvent evt)
    {
        // Receives all events implementing IGameEvent
    }
}
```

### Delegate-based Events

```csharp
public class ScoreManager : MonoBehaviour
{
    [InjectEvent]
    public Action<ScoreChangedEvent> OnScoreChanged;
    
    void Start()
    {
        OnScoreChanged += HandleScoreChanged;
    }
    
    void HandleScoreChanged(ScoreChangedEvent evt) { }
}
```

## Commands

Commands execute automatically when specific events occur:

```csharp
public class SaveGameCommand : ICommand
{
    private ISaveService _saveService;
    private GameSavedEvent _event;
    
    public SaveGameCommand(ISaveService saveService)
    {
        _saveService = saveService;
    }
    
    [InjectEvent]
    public void SetEvent(GameSavedEvent evt)
    {
        _event = evt;
    }
    
    public void Execute()
    {
        _saveService.Save(_event.SlotId);
    }
}

// Registration
context.RegisterCommand<GameSavedEvent, SaveGameCommand>();
```

## Multiple Contexts

For separate dependency scopes:

```csharp
// In BInject/Resources/BInjectSettings, add context names

// Create named context
Context.Create("game_context");
Context.Create("ui_context");

// Set parent for inheritance
Context.Create("level_context")
       .SetParentContext("game_context");
```

Set context in Inspector on `Injector` component.

## HierarchyContext

For GameObject-specific dependency scopes:

```csharp
public class RoomContext : HierarchyContext
{
    private Context _context;
    
    public override Context GetContext()
    {
        if (_context == null)
        {
            _context = Context.CreateLocal() // CreateLocal for non-global
                .SetParentContext("game_context")
                .RegisterDependency(new RoomData());
        }
        return _context;
    }
    
    void OnDestroy()
    {
        _context.Destroy(); // Always destroy local contexts
    }
}
```

Enable "Use Hierarchy" on child `Injector` components.

## Context Lifecycle

```csharp
// Check if context exists
if (Context.Exists("game_context"))
{
    // ...
}

// Destroy context (also destroys child contexts and GameObjects with Injectors)
context.Destroy();

// Hook into destruction
context.OnContextDestroyed += HandleDestroyed;
```

## Best Practices

1. **Method Injection** - Prefer `[Inject]` on methods for explicit dependencies
2. **Interface Registration** - Register as interfaces for testability
3. **Execution Order** - Always configure Script Execution Order
4. **Context Lifetime** - Destroy contexts in `OnDestroy()` when using `CreateLocal()`
5. **Single Context** - Use one context when possible; multiple only for isolation
6. **Avoid Service Locators** - Use `IInstantiator` sparingly, prefer constructor injection

## Common Patterns

### Service Locator Alternative

```csharp
// Instead of singleton GameManager.Instance
[Inject]
public GameManager GameManager { get; set; }
```

### Testing with Mocks

```csharp
// Production
context.RegisterTypeAs<NetworkService, INetworkService>();

// Test
context.RegisterDependencyAs<MockNetworkService, INetworkService>(new MockNetworkService());
```

### Scene-Specific Dependencies

```csharp
// Main context (persistent)
Context.Create("main")
    .RegisterDependency(new AudioManager());

// Level context (destroyed with scene)
Context.Create("level")
    .SetParentContext("main")
    .RegisterDependency(new LevelData());
```

## Troubleshooting

| Issue | Solution |
|-------|----------|
| Dependencies null in Awake | Check Script Execution Order |
| "Type not registered" | Ensure registration happens before injection |
| Duplicate events | Component registered both as dependency and Injector target |
| Context cycling | Don't set parent to self or descendant |
| Null context | Ensure context created before Injector awakens |

## Package Location

The package is located at: `Packages/com.sergeysychov.behaviour_inject/`

Key files:
- `Scripts/Context.cs` - Main context API
- `Scripts/Injector.cs` - MonoBehaviour injector component
- `Scripts/Attributes.cs` - `[Inject]`, `[Create]`, `[InjectEvent]`
- `Scripts/DependencyFactory.cs` - Factory base class
- `Scripts/ICommand.cs` - Command interface
- `Scripts/HierarchyContext.cs` - Hierarchy-based context
