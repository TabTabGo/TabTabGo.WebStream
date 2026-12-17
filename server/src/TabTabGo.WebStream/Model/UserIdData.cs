using System;

namespace TabTabGo.WebStream.Model
{
    /// <summary>
    /// The identity a message is addressed to: a user inside a tenant. Two values are equal when both ids are equal
    /// (ordinal, case-sensitive). A missing tenant is the empty string, on the write path and on the read path alike.
    /// </summary>
    public class UserIdData : IEquatable<UserIdData>
    {
        private string _tenantId = string.Empty;

        /// <summary>The tenant of the user; never <c>null</c>, a missing tenant is <see cref="string.Empty"/>.</summary>
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public string TenantId
        {
            get => _tenantId;
            set => _tenantId = value ?? string.Empty;
        }

        /// <summary>
        /// The id of the user.
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Creates the key of a user; a missing tenant becomes the empty string.
        /// </summary>
        public static UserIdData From(string userId, string? tenantId)
        {
            return new UserIdData { TenantId = tenantId, UserId = userId };
        }

        /// <inheritdoc />
        public bool Equals(UserIdData? other) =>
            other is not null
            && string.Equals(UserId, other.UserId, StringComparison.Ordinal)
            && string.Equals(TenantId, other.TenantId, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as UserIdData);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(UserId, TenantId);

        /// <inheritdoc />
        public override string ToString() => $"{TenantId}/{UserId}";
    }
}
