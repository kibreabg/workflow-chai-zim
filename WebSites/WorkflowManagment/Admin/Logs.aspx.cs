using System;
using System.Web.UI.WebControls;
using Microsoft.Practices.ObjectBuilder;
using Chai.WorkflowManagment.Shared;
using Chai.WorkflowManagment.CoreDomain.Users;
using Chai.WorkflowManagment.CoreDomain.Audit;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

namespace Chai.WorkflowManagment.Modules.Admin.Views
{
    public partial class Logs : Microsoft.Practices.CompositeWeb.Web.UI.Page, ILogsView
    {
        private LogsPresenter _presenter;

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!this.IsPostBack)
            {
                this._presenter.OnViewInitialized();
                BindAuditModules();
                BindAuditActions();
                UploadFile();
            }
            this._presenter.OnViewLoaded();
        }

        [CreateNew]
        public LogsPresenter Presenter
        {
            get
            {
                return this._presenter;
            }
            set
            {
                if (value == null)
                    throw new ArgumentNullException("value");

                this._presenter = value;
                this._presenter.View = this;
            }
        }

        protected void DownloadFile(object sender, EventArgs e)
        {
            string filePath = (sender as LinkButton).CommandArgument;
            Response.ContentType = "text/plain";
            Response.AppendHeader("Content-Disposition", "attachment; filename=" + Path.GetFileName(filePath));
            Response.WriteFile(filePath);
            Response.End();
        }

        protected void ClearFile(object sender, EventArgs e)
        {
            string filePath = (sender as LinkButton).CommandArgument;
            if (File.Exists(filePath))
            {
                File.WriteAllText(filePath, string.Empty);
                UploadFile();
            }
        }

        protected void ViewFile(object sender, EventArgs e)
        {
            string filePath = (sender as LinkButton).CommandArgument;
            if (string.Equals(filePath, "structured-workflow-audit", StringComparison.Ordinal))
            {
                LoadStructuredAuditEvents();
                return;
            }

            if (File.Exists(filePath))
            {
                pnlStructuredAuditTrail.Visible = false;
                if (Path.GetFileName(filePath).Equals("ErrorExceptions.log", StringComparison.OrdinalIgnoreCase))
                {
                    pnlLogDetails.Visible = false;
                    pnlExceptionManager.Visible = true;
                    LoadExceptions(filePath);
                }
                else
                {
                    pnlExceptionManager.Visible = false;
                    litLogDetails.Text = File.ReadAllText(filePath);
                    pnlLogDetails.Visible = true;
                }
            }
        }

        private void LoadStructuredAuditEvents()
        {
            pnlLogDetails.Visible = false;
            pnlExceptionManager.Visible = false;
            pnlStructuredAuditTrail.Visible = true;
            DateTime? occurredFromUtc;
            DateTime? occurredBeforeUtc;
            string errorMessage;
            if (!TryGetAuditFilters(out occurredFromUtc, out occurredBeforeUtc, out errorMessage))
            {
                lblAuditFilterError.Text = errorMessage;
                lblAuditFilterError.Visible = true;
                grvAuditTrailEvents.DataSource = null;
                grvAuditTrailEvents.DataBind();
                return;
            }

            lblAuditFilterError.Visible = false;
            BindAuditTrailEvents(
                occurredFromUtc,
                occurredBeforeUtc,
                ddlAuditModule.SelectedValue,
                txtAuditActor.Text.Trim(),
                ddlAuditAction.SelectedValue,
                txtAuditReference.Text.Trim(),
                txtAuditStatus.Text.Trim());
        }

        protected void btnApplyAuditFilters_Click(object sender, EventArgs e)
        {
            DateTime? occurredFromUtc;
            DateTime? occurredBeforeUtc;
            string errorMessage;
            if (!TryGetAuditFilters(out occurredFromUtc, out occurredBeforeUtc, out errorMessage))
            {
                lblAuditFilterError.Text = errorMessage;
                lblAuditFilterError.Visible = true;
                pnlStructuredAuditTrail.Visible = true;
                pnlLogDetails.Visible = false;
                pnlExceptionManager.Visible = false;
                grvAuditTrailEvents.DataSource = null;
                grvAuditTrailEvents.DataBind();
                return;
            }

            lblAuditFilterError.Visible = false;
            pnlStructuredAuditTrail.Visible = true;
            pnlLogDetails.Visible = false;
            pnlExceptionManager.Visible = false;
            BindAuditTrailEvents(
                occurredFromUtc,
                occurredBeforeUtc,
                ddlAuditModule.SelectedValue,
                txtAuditActor.Text.Trim(),
                ddlAuditAction.SelectedValue,
                txtAuditReference.Text.Trim(),
                txtAuditStatus.Text.Trim());
        }

        protected void btnClearAuditFilters_Click(object sender, EventArgs e)
        {
            txtAuditDateFrom.Text = string.Empty;
            txtAuditDateTo.Text = string.Empty;
            ddlAuditModule.SelectedIndex = 0;
            txtAuditActor.Text = string.Empty;
            ddlAuditAction.SelectedIndex = 0;
            txtAuditReference.Text = string.Empty;
            txtAuditStatus.Text = string.Empty;
            lblAuditFilterError.Visible = false;
            pnlStructuredAuditTrail.Visible = true;
            pnlLogDetails.Visible = false;
            pnlExceptionManager.Visible = false;
            BindAuditTrailEvents(null, null, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
        }

        private bool TryGetAuditFilters(out DateTime? occurredFromUtc, out DateTime? occurredBeforeUtc, out string errorMessage)
        {
            occurredFromUtc = null;
            occurredBeforeUtc = null;
            errorMessage = null;

            DateTime parsedFrom;
            if (!string.IsNullOrWhiteSpace(txtAuditDateFrom.Text))
            {
                if (!DateTime.TryParseExact(txtAuditDateFrom.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedFrom))
                {
                    errorMessage = "Enter a valid From (UTC) date in YYYY-MM-DD format.";
                    return false;
                }
                occurredFromUtc = DateTime.SpecifyKind(parsedFrom.Date, DateTimeKind.Utc);
            }

            DateTime parsedTo;
            if (!string.IsNullOrWhiteSpace(txtAuditDateTo.Text))
            {
                if (!DateTime.TryParseExact(txtAuditDateTo.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedTo))
                {
                    errorMessage = "Enter a valid To (UTC) date in YYYY-MM-DD format.";
                    return false;
                }
                if (parsedTo.Date == DateTime.MaxValue.Date)
                {
                    errorMessage = "The To (UTC) date is outside the supported range.";
                    return false;
                }
                occurredBeforeUtc = DateTime.SpecifyKind(parsedTo.Date.AddDays(1), DateTimeKind.Utc);
            }

            if (occurredFromUtc.HasValue && occurredBeforeUtc.HasValue && occurredFromUtc.Value >= occurredBeforeUtc.Value)
            {
                errorMessage = "From (UTC) must be on or before To (UTC).";
                return false;
            }

            if (txtAuditActor.Text.Trim().Length > 200 ||
                txtAuditReference.Text.Trim().Length > 200 ||
                txtAuditStatus.Text.Trim().Length > 50)
            {
                errorMessage = "Actor and reference filters must be 200 characters or fewer; status must be 50 characters or fewer.";
                return false;
            }

            if (ddlAuditModule.SelectedValue.Length > 100 ||
                ddlAuditModule.Items.FindByValue(ddlAuditModule.SelectedValue) == null)
            {
                errorMessage = "Select a valid module.";
                return false;
            }

            if (ddlAuditAction.Items.FindByValue(ddlAuditAction.SelectedValue) == null)
            {
                errorMessage = "Select a valid action.";
                return false;
            }

            return true;
        }

        private void BindAuditModules()
        {
            ddlAuditModule.Items.Clear();
            ddlAuditModule.Items.Add(new ListItem("All modules", string.Empty));
            foreach (string module in _presenter.GetAuditModules())
            {
                if (!string.IsNullOrEmpty(module))
                    ddlAuditModule.Items.Add(new ListItem(module, module));
            }
        }

        private void BindAuditActions()
        {
            ddlAuditAction.Items.Clear();
            ddlAuditAction.Items.Add(new ListItem("All actions", string.Empty));
            foreach (string action in _presenter.GetAuditActions())
            {
                if (!string.IsNullOrEmpty(action))
                    ddlAuditAction.Items.Add(new ListItem(action.Replace('_', ' '), action));
            }
        }

        private void BindAuditTrailEvents(DateTime? occurredFromUtc, DateTime? occurredBeforeUtc, string module, string actor, string action, string reference, string status)
        {
            grvAuditTrailEvents.DataSource = _presenter.GetAuditTrailEvents(
                occurredFromUtc, occurredBeforeUtc, module, actor, action, reference, status, 100);
            grvAuditTrailEvents.DataBind();
        }

        private void LoadExceptions(string filePath)
        {
            List<ExceptionEntry> exceptions = ParseExceptions(filePath);
            Session["LogExceptions"] = exceptions;
            lstExceptionTitles.DataSource = exceptions;
            lstExceptionTitles.DataTextField = "Title";
            lstExceptionTitles.DataValueField = "Id";
            lstExceptionTitles.DataBind();
        }

        private List<ExceptionEntry> ParseExceptions(string filePath)
        {
            // Each call to ExceptionUtility.LogException writes one block:
            //   [Inner Exception Type / Inner Exception / Inner Source / Inner Stack Trace]  (optional)
            //   Exception Type / Exception / Source / Stack Trace                            (always)
            // A new block therefore starts at "Inner Exception Type:" or at a second
            // "Exception Type:" line (an exception logged without an inner exception).
            List<ExceptionEntry> entries = new List<ExceptionEntry>();
            string[] lines = File.ReadAllLines(filePath);
            StringBuilder currentEntry = new StringBuilder();
            string currentTitle = null;
            string currentTimestamp = string.Empty;
            bool topLevelTypeSeen = false;
            int id = 0;

            foreach (string line in lines)
            {
                bool isInnerTypeLine = line.Contains("Inner Exception Type:");
                bool isTopTypeLine = !isInnerTypeLine && line.Contains("Exception Type:");

                if (isInnerTypeLine || isTopTypeLine)
                {
                    bool isNewBlock = isInnerTypeLine || topLevelTypeSeen;

                    if (isNewBlock && currentEntry.Length > 0)
                    {
                        entries.Add(CreateEntry(id++, currentTitle, currentTimestamp, currentEntry.ToString()));
                        currentEntry.Clear();
                        currentTitle = null;
                        topLevelTypeSeen = false;
                    }

                    currentTimestamp = ExtractTimestamp(line);
                }

                if (isTopTypeLine)
                {
                    // The top-level exception type identifies the whole entry
                    currentTitle = ExtractValue(line, "Exception Type:");
                    topLevelTypeSeen = true;
                }
                else if (!topLevelTypeSeen && isInnerTypeLine && currentTitle == null)
                {
                    // Fall back to the inner exception type until the top-level type appears
                    currentTitle = ExtractValue(line, "Inner Exception Type:");
                }

                currentEntry.AppendLine(line);
            }

            if (currentEntry.Length > 0)
            {
                entries.Add(CreateEntry(id++, currentTitle, currentTimestamp, currentEntry.ToString()));
            }

            entries.Reverse(); // Show latest first
            return entries;
        }

        private static ExceptionEntry CreateEntry(int id, string title, string timestamp, string details)
        {
            string displayTitle = string.IsNullOrEmpty(title) ? "Unknown Exception" : title;
            if (!string.IsNullOrEmpty(timestamp))
            {
                displayTitle = string.Format("{0}  ({1})", displayTitle, timestamp);
            }
            return new ExceptionEntry { Id = id, Title = displayTitle, Details = details };
        }

        private static string ExtractTimestamp(string line)
        {
            // log4net pattern: 2026-08-21 19:48:16,496 [thread] LEVEL logger - message
            int firstSpace = line.IndexOf(' ');
            int secondSpace = firstSpace > 0 ? line.IndexOf(' ', firstSpace + 1) : -1;
            return secondSpace > 0 ? line.Substring(0, secondSpace) : string.Empty;
        }

        private static string ExtractValue(string line, string marker)
        {
            int index = line.IndexOf(marker);
            return index >= 0 ? line.Substring(index + marker.Length).Trim() : string.Empty;
        }

        protected void lstExceptionTitles_SelectedIndexChanged(object sender, EventArgs e)
        {
            List<ExceptionEntry> exceptions = Session["LogExceptions"] as List<ExceptionEntry>;
            if (exceptions != null && lstExceptionTitles.SelectedIndex != -1)
            {
                int id = int.Parse(lstExceptionTitles.SelectedValue);
                ExceptionEntry entry = exceptions.Find(x => x.Id == id);
                if (entry != null)
                {
                    litExceptionDetails.Text = entry.Details;
                }
            }
        }

        protected void btnCloseExceptionManager_Click(object sender, EventArgs e)
        {
            pnlExceptionManager.Visible = false;
        }

        protected void btnClose_Click(object sender, EventArgs e)
        {
            pnlLogDetails.Visible = false;
            pnlStructuredAuditTrail.Visible = false;
        }

        private void UploadFile()
        {
            string AuditLog = Server.MapPath("~/AuditTrail.Log");
            string Errorlog = Server.MapPath("~/ErrorExceptions.Log");
            string FailedLoginslog = Server.MapPath("~/FailedLogins.Log");

            IList<Log> attachments = new List<Log>();
            Log l = new Log();
            l.FilePath = AuditLog;
            l.fileName = "Audit Trail (legacy file)";
            attachments.Add(l);
            Log structuredAudit = new Log();
            structuredAudit.FilePath = "structured-workflow-audit";
            structuredAudit.fileName = "Structured Audit Trail";
            structuredAudit.IsStructuredAuditTrail = true;
            attachments.Add(structuredAudit);
            Log l2 = new Log();
            l2.FilePath = Errorlog;
            l2.fileName = "Exceptions";
            attachments.Add(l2);
            Log l3 = new Log();
            l3.FilePath = FailedLoginslog;
            l3.fileName = "Failed Login Attempts";
            attachments.Add(l3);

            grvAttachments.DataSource = attachments;
            grvAttachments.DataBind();

        }

        [Serializable]
        public class ExceptionEntry
        {
            public int Id { get; set; }
            public string Title { get; set; }
            public string Details { get; set; }
        }

        public class Log
        {
            private string _fileName;
            private string _filePath;
            public  string fileName
            {
                get { return _fileName; }
                set { _fileName = value; }
            }
            public string FilePath
            {
                get { return _filePath; }
                set { _filePath = value; }
            }
            public bool IsStructuredAuditTrail { get; set; }
        }
     
  
}
}
