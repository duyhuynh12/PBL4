using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Agent
{
    public enum AgentStatus
    {
        Connecting,
        Registering,
        Idle,
        Downloading,
        Processing,
        Reconnecting,
        Disconnected
    }
}
