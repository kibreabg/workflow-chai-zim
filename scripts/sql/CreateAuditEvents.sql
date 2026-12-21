/*
    Run against the application's WorkflowManagment database before deploying
    structured workflow audit events. Safe to re-run.
    No existing workflow data is changed.
*/
IF OBJECT_ID(N'dbo.WorkflowAuditEvents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkflowAuditEvents
    (
        Id INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_WorkflowAuditEvents PRIMARY KEY,
        OccurredUtc DATETIME2(3) NOT NULL,
        ActorUserId INT NULL,
        ActorName NVARCHAR(200) NOT NULL,
        Module NVARCHAR(100) NOT NULL,
        EntityType NVARCHAR(150) NOT NULL,
        EventType NVARCHAR(30) NOT NULL,
        EntityId INT NOT NULL,
        [Reference] NVARCHAR(200) NULL,
        SecondaryReference NVARCHAR(200) NULL,
        [Status] NVARCHAR(50) NULL,
        WorkflowLevel INT NULL,
        RejectionReason NVARCHAR(1000) NULL
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_WorkflowAuditEvents_OccurredUtc'
      AND object_id = OBJECT_ID(N'dbo.WorkflowAuditEvents')
)
BEGIN
    CREATE INDEX IX_WorkflowAuditEvents_OccurredUtc
        ON dbo.WorkflowAuditEvents (OccurredUtc DESC, Id DESC);
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_WorkflowAuditEvents_WorkflowEntity'
      AND object_id = OBJECT_ID(N'dbo.WorkflowAuditEvents')
)
BEGIN
    CREATE INDEX IX_WorkflowAuditEvents_WorkflowEntity
        ON dbo.WorkflowAuditEvents (Module, EntityType, EntityId);
END;
