using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TabTabGo.WebStream.MessageStorage.Entites
{
    /// <summary>
    /// Which way a stored message travelled.
    /// </summary>
    public enum Direction
    {
        /// <summary>
        /// Received from a client.
        /// </summary>
        In=1,
        /// <summary>
        /// Sent to a client.
        /// </summary>
        Out=2
    }
}
