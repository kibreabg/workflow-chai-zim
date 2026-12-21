using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chai.WorkflowManagment.CoreDomain;
using Chai.WorkflowManagment.CoreDomain.Audit;
using Chai.WorkflowManagment.CoreDomain.DataAccess;
using Chai.WorkflowManagment.CoreDomain.Users;

namespace Chai.WorkflowManagment.Services
{
    /// <summary>
    /// Shared writer and query helpers for structured workflow history.
    /// </summary>
    public static class WorkflowAuditEventService
    {
        public static bool TryCreateSubmissionEvent(object workflowItem, AppUser actor, out WorkflowAuditEvent auditEvent)
        {
            auditEvent = null;
            if (!IsWorkflowRequest(workflowItem))
                return false;

            string status = GetStringProperty(workflowItem, "ProgressStatus");
            if (!IsSubmissionStatus(status))
                status = GetStringProperty(workflowItem, "CurrentStatus");
            if (!IsSubmissionStatus(status))
                return false;

            auditEvent = CreateEvent(workflowItem, actor, "Submitted", status, null, null);
            return true;
        }

        public static bool TryCreateDecisionEvent(object workflowItem, AppUser actor, out WorkflowAuditEvent auditEvent)
        {
            auditEvent = null;
            if (!IsWorkflowRequest(workflowItem))
                return false;

            object statusRecord;
            string status = GetDecisionStatus(workflowItem, out statusRecord);
            if (!IsDecisionStatus(status))
                return false;

            auditEvent = CreateEvent(
                workflowItem,
                actor,
                NormalizeWorkflowAction(status),
                status,
                string.Equals(NormalizeWorkflowAction(status), "Rejected", StringComparison.OrdinalIgnoreCase)
                    ? statusRecord == null
                        ? GetStringProperty(workflowItem, "RejectedReason")
                        : GetStringProperty(statusRecord, "RejectedReason")
                    : null,
                statusRecord == null
                    ? GetNullableIntProperty(workflowItem, "WorkflowLevel")
                    : GetNullableIntProperty(statusRecord, "WorkflowLevel"));

            return true;
        }

        public static void AddEvent(IWorkspace workspace, WorkflowAuditEvent auditEvent, int entityId)
        {
            auditEvent.EntityId = entityId;
            workspace.Add(auditEvent);
            workspace.CommitChanges();
        }

        public static IList<WorkflowAuditEvent> GetEvents(
            IReadOnlyWorkspace workspace,
            DateTime? occurredFromUtc,
            DateTime? occurredBeforeUtc,
            string module,
            string actor,
            string action,
            string reference,
            string status,
            int maximumRows)
        {
            int rowLimit = Math.Max(1, Math.Min(maximumRows, 100));
            IQueryable<WorkflowAuditEvent> events = workspace.Queryable<WorkflowAuditEvent>();

            if (occurredFromUtc.HasValue)
                events = events.Where(x => x.OccurredUtc >= occurredFromUtc.Value);
            if (occurredBeforeUtc.HasValue)
                events = events.Where(x => x.OccurredUtc < occurredBeforeUtc.Value);
            if (!string.IsNullOrEmpty(module))
                events = events.Where(x => x.Module == module);
            if (!string.IsNullOrEmpty(actor))
                events = events.Where(x => x.ActorName.Contains(actor));
            if (!string.IsNullOrEmpty(action))
                events = events.Where(x => x.EventType == action);
            if (!string.IsNullOrEmpty(reference))
                events = events.Where(x =>
                    (x.Reference != null && x.Reference.Contains(reference)) ||
                    (x.SecondaryReference != null && x.SecondaryReference.Contains(reference)));
            if (!string.IsNullOrEmpty(status))
                events = events.Where(x => x.Status != null && x.Status.Contains(status));

            return events.OrderByDescending(x => x.OccurredUtc)
                .ThenByDescending(x => x.Id)
                .Take(rowLimit)
                .ToList();
        }

        public static IList<string> GetModules(IReadOnlyWorkspace workspace)
        {
            return workspace.Queryable<WorkflowAuditEvent>()
                .Select(x => x.Module)
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }

        public static IList<string> GetActions(IReadOnlyWorkspace workspace)
        {
            return workspace.Queryable<WorkflowAuditEvent>()
                .Select(x => x.EventType)
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }

        private static bool IsWorkflowRequest(object item)
        {
            if (item == null)
                return false;

            Type itemType = GetDomainType(item.GetType());
            string typeName = itemType.Name;
            string typeNamespace = itemType.Namespace ?? string.Empty;
            if (typeName == "Supplier" &&
                typeNamespace.Contains(".CoreDomain.Setting") &&
                itemType.GetProperty("VendorRequestStatuses") != null)
                return true;

            if (!typeName.EndsWith("Request", StringComparison.Ordinal) ||
                !(typeNamespace.Contains(".CoreDomain.Request") || typeNamespace.Contains(".CoreDomain.Requests")))
                return false;

            switch (typeName)
            {
                case "BankPaymentRequest":
                case "BidAnalysisRequest":
                case "CabRequest":
                case "CashPaymentRequest":
                case "CostSharingRequest":
                case "ExpenseLiquidationRequest":
                case "FuelCardRequest":
                case "InventoryRequest":
                case "LeaveRequest":
                case "OperationalControlRequest":
                case "PurchaseRequest":
                case "SoleVendorRequest":
                case "TravelAdvanceRequest":
                case "VehicleRequest":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsSubmissionStatus(string status)
        {
            return string.Equals(status, "InProgress", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(status, "Submitted", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDecisionStatus(string status)
        {
            string normalizedStatus = NormalizeWorkflowAction(status);
            switch (normalizedStatus == null ? null : normalizedStatus.ToUpperInvariant())
            {
                case "APPROVED":
                case "REVIEWED":
                case "AUTHORIZED":
                case "PREPARED":
                case "EXPENSED":
                case "PAY":
                case "COMPLETED":
                case "ISSUED":
                case "BANK PAYMENT":
                case "REJECTED":
                    return true;
                default:
                    return false;
            }
        }

        private static string NormalizeWorkflowAction(string status)
        {
            return status == null ? null : status.Replace('_', ' ').Trim();
        }

        private static string GetDecisionStatus(object workflowItem, out object statusRecord)
        {
            statusRecord = null;
            string directStatus = GetStringProperty(workflowItem, "ApprovalStatus");
            if (IsDecisionStatus(directStatus))
                return directStatus;

            object latestRecord = null;
            foreach (PropertyInfo property in workflowItem.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!property.Name.EndsWith("Statuses", StringComparison.Ordinal) ||
                    !typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
                    continue;

                IEnumerable records = property.GetValue(workflowItem, null) as IEnumerable;

                if (records == null)
                    continue;

                foreach (object record in records)
                {
                    if (record != null && !string.IsNullOrEmpty(GetStringProperty(record, "ApprovalStatus")))
                        latestRecord = record;
                }
            }

            if (latestRecord == null)
                return GetStringProperty(workflowItem, "CurrentStatus");

            statusRecord = latestRecord;
            return GetStringProperty(latestRecord, "ApprovalStatus");
        }

        private static WorkflowAuditEvent CreateEvent(
            object workflowItem,
            AppUser actor,
            string eventType,
            string status,
            string rejectionReason,
            int? workflowLevel)
        {
            string reference = FindReference(workflowItem, "RequestNo", "RequestNumber", "TravelAdvanceNo");
            string secondaryReference = FindReference(workflowItem, "VoucherNo");
            if (string.IsNullOrEmpty(reference))
                reference = FindAnyReference(workflowItem);

            if (string.IsNullOrEmpty(reference) && string.IsNullOrEmpty(secondaryReference))
                reference = FindNestedReference(workflowItem);

            if (string.IsNullOrEmpty(secondaryReference))
                secondaryReference = FindNestedReference(workflowItem, "VoucherNo");

            return new WorkflowAuditEvent
            {
                OccurredUtc = DateTime.UtcNow,
                ActorUserId = actor == null ? (int?)null : actor.Id,
                ActorName = GetActorName(actor),
                Module = GetWorkflowName(GetDomainType(workflowItem.GetType()).Name),
                EntityType = GetDomainType(workflowItem.GetType()).Name,
                EventType = eventType,
                EntityId = GetNullableIntProperty(workflowItem, "Id") ?? 0,
                Reference = Truncate(reference, 200),
                SecondaryReference = Truncate(secondaryReference, 200),
                Status = Truncate(NormalizeWorkflowAction(status), 50),
                WorkflowLevel = workflowLevel ?? GetNullableIntProperty(workflowItem, "CurrentLevel"),
                RejectionReason = Truncate(rejectionReason, 1000)
            };
        }

        private static string GetWorkflowName(string typeName)
        {
            if (typeName == "Supplier")
                return "Vendor";

            string name = typeName.EndsWith("Request", StringComparison.Ordinal)
                ? typeName.Substring(0, typeName.Length - "Request".Length)
                : typeName;

            System.Text.StringBuilder result = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]))
                    result.Append(' ');
                result.Append(name[i]);
            }
            return result.ToString();
        }

        private static string GetActorName(AppUser actor)
        {
            if (actor == null)
                return "Unknown actor";
            if (!string.IsNullOrWhiteSpace(actor.FullName))
                return actor.FullName;
            if (!string.IsNullOrWhiteSpace(actor.UserName))
                return actor.UserName;
            return "Unknown actor";
        }

        private static Type GetDomainType(Type itemType)
        {
            while (itemType != null &&
                itemType.Namespace != null &&
                itemType.Namespace.IndexOf("DynamicProxies", StringComparison.Ordinal) >= 0 &&
                itemType.BaseType != null)
            {
                itemType = itemType.BaseType;
            }
            return itemType;
        }

        private static string FindReference(object item, params string[] names)
        {
            foreach (string name in names)
            {
                string value = GetStringProperty(item, name);
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return null;
        }

        private static string FindAnyReference(object item)
        {
            foreach (PropertyInfo property in item.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.PropertyType != typeof(string) ||
                    !property.Name.EndsWith("No", StringComparison.OrdinalIgnoreCase))
                    continue;

                string value = GetStringProperty(item, property.Name);
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return null;
        }

        private static string FindNestedReference(object item, string propertyName = null)
        {
            foreach (PropertyInfo property in item.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!property.Name.EndsWith("Request", StringComparison.Ordinal) ||
                    property.PropertyType == typeof(string))
                    continue;

                object nested = property.GetValue(item, null);
                if (nested == null)
                    continue;

                string value = propertyName == null
                    ? FindReference(nested, "RequestNo", "RequestNumber", "TravelAdvanceNo")
                    : GetStringProperty(nested, propertyName);
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return null;
        }

        private static string GetStringProperty(object item, string propertyName)
        {
            object value = GetPropertyValue(item, propertyName);
            return value == null ? null : Convert.ToString(value);
        }

        private static int? GetNullableIntProperty(object item, string propertyName)
        {
            object value = GetPropertyValue(item, propertyName);
            if (value == null)
                return null;

            int converted;
            return int.TryParse(Convert.ToString(value), out converted) ? (int?)converted : null;
        }

        private static object GetPropertyValue(object item, string propertyName)
        {
            if (item == null)
                return null;
            PropertyInfo property = item.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
            if (property == null)
                return null;

            return property.GetValue(item, null);
        }

        private static string Truncate(string value, int maximumLength)
        {
            if (value == null || value.Length <= maximumLength)
                return value;
            return value.Substring(0, maximumLength);
        }
    }
}
