namespace AMG.Interfaces
{
    public interface ITaskWork
    {
        public int Points { get; }
        public bool Execute();
        public void Cancel();
    }
}
