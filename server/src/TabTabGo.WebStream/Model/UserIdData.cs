namespace TabTabGo.WebStream.Model
{
    public class UserIdData
    {
        public string TenantId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;

        public static UserIdData From(string userId, string tenantId)
        {
            return new UserIdData { TenantId = tenantId, UserId = userId };
        }
    }
}
