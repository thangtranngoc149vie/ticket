namespace Ticket.Api.Security;

public static class TicketPermissions
{
    public const string Read = "crm:ticket:read";
    public const string Update = "crm:ticket:update";
    public const string Comment = "crm:ticket:comment";
    public const string Attach = "crm:ticket:attach";
    public const string Tag = "crm:ticket:tag";
    public const string Pause = "crm:ticket:pause";
    public const string Resume = "crm:ticket:resume";
    public const string Close = "crm:ticket:close";
    public const string ViewInternalNote = "crm:ticket:view_internal_note";
    public const string WorkflowControl = "crm:workflow:control";
    public const string SlaView = "crm:sla:view";
}
