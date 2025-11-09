using System;
using System.Collections.Generic;
using System.Linq;
using Master.Tasks;
using System.Collections.Generic;

namespace Master.Agent
{
    public class AgentManager
    {
        // Dùng Dictionary để truy cập Agent bằng IP:Port (Key) cực nhanh
        private readonly Dictionary<string, AgentInfo> agents = new Dictionary<string, AgentInfo>();
        private readonly object agentLock = new object(); // Khóa để đảm bảo an toàn luồng

        public List<AgentInfo> GetAllAgents()
        {
            lock (agentLock)
            {
                return agents.Values.ToList();
            }
        }

        public AgentInfo AddAgent(string ip, int port)
        {
            lock (agentLock)
            {
                string key = $"{ip}:{port}";
                if (!agents.ContainsKey(key))
                {
                    var newAgent = new AgentInfo(ip, port);
                    agents[key] = newAgent;
                    return newAgent;
                }
                return agents[key];
            }
        }

        public AgentInfo RemoveAgent(string ip, int port)
        {
            lock (agentLock)
            {
                string key = $"{ip}:{port}";
                if (agents.TryGetValue(key, out AgentInfo agent))
                {
                    agents.Remove(key);
                    return agent;
                }
                return null;
            }
        }

        public AgentInfo GetAgent(string ip, int port)
        {
            lock (agentLock)
            {
                string key = $"{ip}:{port}";
                agents.TryGetValue(key, out AgentInfo agent);
                return agent;
            }
        }

        public void UpdateHeartbeat(string ip, int port)
        {
            var agent = GetAgent(ip, port);
            if (agent != null)
            {
                agent.RefreshHeartbeat();
            }
        }

        public AgentInfo GetIdleAgent()
        {
            lock (agentLock)
            {
                // Tìm agent đầu tiên rảnh và còn sống
                return agents.Values.FirstOrDefault(a =>
                    a.Status == AgentStatus.Idle &&
                    (DateTime.Now - a.LastHeartbeat).TotalSeconds < 45); // An toàn
            }
        }

       
        public List<MasterTask> FindAndKillDeadAgents(int heartbeatTimeoutSeconds = 45)
        {
            var tasksToReassign = new List<MasterTask>();
            lock (agentLock)
            {
               
                foreach (var agent in agents.Values.ToList())
                {
                    if (agent.Status == AgentStatus.Dead) continue; // Bỏ qua nếu đã chết

                    var timeSinceHeartbeat = (DateTime.Now - agent.LastHeartbeat).TotalSeconds;

                    if (timeSinceHeartbeat > heartbeatTimeoutSeconds)
                    {
                        // Agent này đã CHẾT!
                        agent.Status = AgentStatus.Dead;
                        Console.WriteLine($"AGENT DEAD: {agent.GetKey()} (No heartbeat for {timeSinceHeartbeat}s)");

                        if (agent.CurrentTask != null)
                        {
                            // Nếu nó đang làm dở task, thu hồi task đó
                            Console.WriteLine($"RE-QUEUING TASK: {agent.CurrentTask.TaskId}");
                            tasksToReassign.Add(agent.CurrentTask);
                            agent.CurrentTask = null; // Gỡ task khỏi agent đã chết
                        }
                    }
                }
            }
            return tasksToReassign;
        }
    }
}