using System;
using Master;
using Master.Agent;
using Master.Tasks;


public class AgentInfo
{
    public string Ip { get; private set; }
    public int Port { get; private set; }
    public AgentStatus Status { get; set; }
    public DateTime LastHeartbeat { get; private set; }
    public MasterTask CurrentTask { get; set; }

    public AgentInfo(string ip, int port )
    {
        Ip = ip;
        Port = port;
        Status = AgentStatus.Idle; // Mặc định là Idle
        LastHeartbeat = DateTime.Now;
        CurrentTask = null;
    }

    public string GetKey()
    {
        return $"{Ip}:{Port}";
    }
    public void RefreshHeartbeat()
    {
        LastHeartbeat = DateTime.Now;
    }
    public void AssignTask (MasterTask task)
    {
        CurrentTask = task;
        Status = AgentStatus.Busy;
        task.AssignedAgent = this;
    }

    // Hoàn thành task
    public void CompleteTask()
    {
        CurrentTask = null;
        Status = AgentStatus.Idle;
    }

}
