namespace TaskModule.Persistence;

public interface ISequenceWriter
{
    Task Write(List<SequenceEntry> entries);
}
