using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Services.Contract
{
    /// <summary>
    /// Keeps the connections of the users: each transport reports a connection here once.
    /// </summary>
    public interface IConnectionManager
    {
        /// <summary>
        /// Registers a new connection of the user.
        /// </summary>
        void RegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null);
        /// <summary>
        /// Registers a new connection of the user.
        /// </summary>
        void UnRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null);
        /// <summary>
        /// Registers a new connection of the user.
        /// </summary>
        void ReRegisterConnection(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null);
        /// <summary>
        /// Registers a new connection of the user.
        /// </summary>
        Task RegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default);
        /// <summary>
        /// Registers a new connection of the user.
        /// </summary>
        Task UnRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default);
        /// <summary>
        /// Registers a new connection of the user.
        /// </summary>
        Task ReRegisterConnectionAsync(string connectionId, UserIdData userId, IDictionary<string, object>? parameters = null, CancellationToken cancellationToken = default);

    }
}
