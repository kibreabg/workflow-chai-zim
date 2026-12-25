using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Chai.WorkflowManagment.CoreDomain.Audit
{
    [Table("WorkflowAuditEvents")]
    public class WorkflowAuditEvent : IEntity
    {
        public int Id { get; set; }

        public DateTime OccurredUtc { get; set; }

        public int? ActorUserId { get; set; }

        [Required]
        [MaxLength(200)]
        public string ActorName { get; set; }

        [Required]
        [MaxLength(100)]
        public string Module { get; set; }

        [Required]
        [MaxLength(150)]
        public string EntityType { get; set; }

        [Required]
        [MaxLength(30)]
        public string EventType { get; set; }

        public int EntityId { get; set; }

        [MaxLength(200)]
        public string Reference { get; set; }

        [MaxLength(200)]
        public string SecondaryReference { get; set; }

        [MaxLength(50)]
        public string Status { get; set; }

        public int? WorkflowLevel { get; set; }

        [MaxLength(1000)]
        public string RejectionReason { get; set; }

    }
}
