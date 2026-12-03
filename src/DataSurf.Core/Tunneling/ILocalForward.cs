namespace DataSurf.Core.Tunneling;

/// <summary>本地端口转发的共同约定：给回环端口，释放即停。</summary>
public interface ILocalForward : IDisposable
{
    int LocalPort { get; }
}
