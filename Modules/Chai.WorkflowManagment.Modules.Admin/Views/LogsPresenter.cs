using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Practices.ObjectBuilder;
using Microsoft.Practices.CompositeWeb;

using Chai.WorkflowManagment.CoreDomain.Users;
using Chai.WorkflowManagment.Shared;
using Chai.WorkflowManagment.CoreDomain.Audit;

namespace Chai.WorkflowManagment.Modules.Admin.Views
{
    public class LogsPresenter : Presenter<ILogsView>
    {
        private AdminController _controller;

        public LogsPresenter([CreateNew] AdminController controller)
        {
            _controller = controller;
        }

        public override void OnViewLoaded()
        {
            // TODO: Implement code that will be executed every time the view loads
        }

        public override void OnViewInitialized()
        {
            // TODO: Implement code that will be executed the first time the view loads
        }

        public AdminController Controller { get { return _controller; } }

        public IList<WorkflowAuditEvent> GetAuditTrailEvents(
            DateTime? occurredFromUtc,
            DateTime? occurredBeforeUtc,
            string module,
            string actor,
            string action,
            string reference,
            string status,
            int maximumRows)
        {
            return _controller.GetAuditTrailEvents(occurredFromUtc, occurredBeforeUtc, module, actor, action, reference, status, maximumRows);
        }

        public IList<string> GetAuditModules()
        {
            return _controller.GetAuditModules();
        }

        public IList<string> GetAuditActions()
        {
            return _controller.GetAuditActions();
        }
       
    }
}




