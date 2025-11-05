using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Master.Agent
{
    public class AgentManager
    {
        private static List<AgentInfo> agents = new List<AgentInfo>();

        public static List<AgentInfo> GetAgents()
        {
            return agents;
        }

        public static void AddAgent(AgentInfo agent)
        {
            agents.Add(agent);
        }
    }
}
