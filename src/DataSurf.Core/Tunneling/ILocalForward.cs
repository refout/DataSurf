namespace DataSurf.Core.Tunneling;

/// <summary>本地端口转发的共同约定：给回环端口，释放即停。</summary>
public interface ILocalForward : IDisposable
{
    /// <summary>本机实际绑定的回环端口，交给连接串改写使用。</summary>
    int LocalPort { get; }
}
