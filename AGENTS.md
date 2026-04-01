# Project rules for Codex

1. Always use context7 when I need code generation, setup or configuration steps, or library/API documentation. This means you should automatically use the Context7 MCP tools to resolve library id and get library docs without me having to explicitly ask.
2. Never use Singleton, always follow Dependency Injection.
3. Never use FindObjectOfType, pass dependencies through DI.