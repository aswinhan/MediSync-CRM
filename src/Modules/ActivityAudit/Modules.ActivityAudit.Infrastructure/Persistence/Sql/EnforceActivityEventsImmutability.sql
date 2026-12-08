-- Enforce strict append-only immutability on audit.ActivityEvents in SQL Server 2025
DENY UPDATE, DELETE ON [audit].[ActivityEvents] TO PUBLIC;
GO
