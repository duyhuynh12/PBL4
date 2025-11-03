using System;
using Master.Agent;

public class AgentInfo
{
    private string Ip;
    private int Port;
    private AgentStatus agentStatus;
    private DateTime lastHeartbeat;

    public AgentInfo(string ip, int port, DateTime lastheartbeat, AgentStatus agentstatus = AgentStatus.Idle )
    {
        Ip = ip;
        Port = port;
        agentStatus = agentstatus;
        lastHeartbeat = lastheartbeat;
    }

    public string GetKey()
    {
        return $"{Ip}:{Port}";
    }
}
