using JobPortal.Domain.Domain.Common;
using System;

namespace JobPortal.Domain.Domain.Entities
{
    public class UserDeviceToken : BaseEntity
    {
        public Guid UserId { get; set; }

        public string Token { get; set; } = string.Empty;

        public string DeviceType { get; set; } = "Web"; // "Web", "Android", "iOS"

        public bool IsActive { get; set; } = true;
    }
}
