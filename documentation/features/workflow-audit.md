# Structured workflow audit trail

## Overview

The shared structured audit event store records workflow submissions and approval-status actions. Events contain a UTC timestamp, actor ID and name, business module, entity type and ID, action, request/reference values, status, workflow level when available, and rejection reason for rejected actions. Module names identify the business workflow (for example, `Cash Payment`), while entity type records the persisted domain type. The deployment script also imports existing records from the earlier Cash Payment-only structured event table when that table exists.

The Request module records submissions explicitly at the successful submit handlers, including resubmissions of existing requests. Ordinary edits and saves that happen before form validation do not create submission events. Expense Liquidation submissions are recorded against the nested Expense Liquidation request while saving its Travel Advance parent. The Approval module records supported status actions (`Approved`, `Reviewed`, `Authorized`, `Prepared`, `Expensed`, `Pay`, `Completed`, `Issued`, `Bank Payment`, and `Rejected`) from the request status history. Both writers save the workflow change and its audit event in the same workspace transaction. Audit records are append-only application events; historical text logs are not imported.

The active request submission paths include Vendor, Bank Payment, Bid Analysis, Cash Payment, Cost Sharing, Expense Liquidation, Fuel Card, Inventory, Leave, Operational Control, Purchase, Sole Vendor, Travel Advance, and Vehicle requests. Approval/rejection paths cover the same workflows. Cab is not currently wired: its page is a Telephone Extensions list and has no Cab request submission handler. Other approval/rejection actions are recorded when the Approval module persists their workflow request status.

## User interface

The Admin Logs page provides a generic **Audit Trail** view showing the latest 100 matching events, newest first. Times and date filters use UTC. Filters are applied server-side before the 100-event limit:

- From and To dates
- Module
- Actor name
- Action
- Reference (matches the primary or secondary reference)
- Status

The existing text-based audit log remains available as **Audit Trail (legacy file)**. Exceptions and Failed Login Attempts are unchanged.

## Database deployment

Events are stored in `dbo.WorkflowAuditEvents`. The application does not create or migrate this table at runtime.

Before deploying an application version that uses structured workflow audit events:

1. Back up the target database.
2. Before deploying or starting the application version that writes structured events, run [`CreateAuditEvents.sql`](../../scripts/sql/CreateAuditEvents.sql) against the target `WorkflowManagment` database using an authorized database deployment account. The deployment identity needs `CREATE TABLE` on the database and `ALTER` on schema `dbo` to create the table and indexes; when the legacy pilot table exists, it also needs `SELECT` on `dbo.CashPaymentRequestAuditEvents` and `SELECT`/`INSERT` on `dbo.WorkflowAuditEvents` for the idempotent migration.
3. Ensure the application database identity has `SELECT` and `INSERT` permissions on `dbo.WorkflowAuditEvents`. No update/delete permissions are required for normal application use.

The script is safe to re-run, creates the table and indexes if they do not already exist, and migrates legacy Cash Payment pilot rows without deleting or altering the source table. It records each imported row's source table and ID so repeated runs do not duplicate events or collapse distinct events with identical values. No runtime database migration is performed. Do not add database credentials to the script or source configuration.

## Scope and limitations

- Events are recorded after the table is deployed; earlier actions are not backfilled.
- Cab does not emit events until an actual Cab submission flow is available and wired.
- The screen shows only the latest 100 matching events and does not provide pagination.
