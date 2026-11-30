namespace FlashcardApp.Models;

/// <summary>A subject (deck) that groups related flashcards, e.g. "Biology".</summary>
public class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>A question-and-answer flashcard that belongs to one subject.</summary>
public class Flashcard
{
    public int Id { get; set; }
    public int SubjectId { get; set; }
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public int TimesCorrect { get; set; }
    public int TimesWrong { get; set; }

    public int Attempts => TimesCorrect + TimesWrong;
}

/// <summary>The saved outcome of one completed (or ended-early) quiz.</summary>
public class QuizResult
{
    public int Id { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = "";   // stored so history survives subject deletion
    public DateTime TakenAt { get; set; }
    public int Total { get; set; }
    public int Correct { get; set; }

    public double Percent => Total == 0 ? 0 : Math.Round(100.0 * Correct / Total, 1);
}

/// <summary>Everything the application persists. Serialised to one JSON file.</summary>
public class DataStore
{
    public int NextId { get; set; } = 1;
    public List<Subject> Subjects { get; set; } = new();
    public List<Flashcard> Cards { get; set; } = new();
    public List<QuizResult> Results { get; set; } = new();
}
