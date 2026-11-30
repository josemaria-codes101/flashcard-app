using System.Globalization;
using FlashcardApp.Models;
using FlashcardApp.Services;

namespace FlashcardApp.UI;

/// <summary>
/// Presentation layer: menus, prompts and output only. All rules live in the Services layer.
/// Input and output are injected (TextReader/TextWriter) so the UI can be tested with scripted input.
/// </summary>
public sealed class ConsoleUi
{
    private readonly FlashcardService _cards;
    private readonly QuizService _quiz;
    private readonly TextReader _in;
    private readonly TextWriter _out;

    /// <summary>Raised when input runs out (e.g. Ctrl+Z / piped input) so we can exit cleanly.</summary>
    private sealed class InputEndedException : Exception { }

    public ConsoleUi(FlashcardService cards, QuizService quiz, TextReader input, TextWriter output)
    {
        _cards = cards;
        _quiz = quiz;
        _in = input;
        _out = output;
    }

    // ================= Main loop =================
    public void Run()
    {
        _out.WriteLine("=====================================");
        _out.WriteLine("   FLASHCARD LEARNING APPLICATION");
        _out.WriteLine("=====================================");
        try
        {
            while (true)
            {
                _out.WriteLine();
                _out.WriteLine("MAIN MENU");
                _out.WriteLine("  1. Manage subjects");
                _out.WriteLine("  2. Manage flashcards");
                _out.WriteLine("  3. Study (take a quiz)");
                _out.WriteLine("  4. View progress");
                _out.WriteLine("  5. Load sample data");
                _out.WriteLine("  0. Exit");
                switch (ReadInt("Choose an option", 0, 5))
                {
                    case 1: SafeRun(SubjectsMenu); break;
                    case 2: SafeRun(CardsMenu); break;
                    case 3: SafeRun(Study); break;
                    case 4: SafeRun(ShowProgress); break;
                    case 5: SafeRun(LoadSamples); break;
                    case 0: _out.WriteLine("Goodbye! Keep learning."); return;
                }
            }
        }
        catch (InputEndedException)
        {
            _out.WriteLine();
            _out.WriteLine("(Input ended - exiting.)");
        }
    }

    /// <summary>Runs an action; business-rule errors are shown instead of crashing the program.</summary>
    private void SafeRun(Action action)
    {
        try { action(); }
        catch (ValidationException ex) { _out.WriteLine($"Error: {ex.Message}"); }
    }

    // ================= Subjects =================
    private void SubjectsMenu()
    {
        while (true)
        {
            _out.WriteLine();
            _out.WriteLine("SUBJECTS");
            _out.WriteLine("  1. List subjects");
            _out.WriteLine("  2. Add subject");
            _out.WriteLine("  3. Rename subject");
            _out.WriteLine("  4. Delete subject");
            _out.WriteLine("  0. Back");
            switch (ReadInt("Choose an option", 0, 4))
            {
                case 1: SafeRun(ListSubjects); break;
                case 2: SafeRun(AddSubject); break;
                case 3: SafeRun(RenameSubject); break;
                case 4: SafeRun(DeleteSubject); break;
                case 0: return;
            }
        }
    }

    private void ListSubjects()
    {
        var subjects = _cards.Subjects;
        if (subjects.Count == 0) { _out.WriteLine("No subjects yet. Add one first."); return; }
        for (int i = 0; i < subjects.Count; i++)
            _out.WriteLine($"  {i + 1}. {subjects[i].Name}  ({_cards.GetCards(subjects[i].Id).Count} cards)");
    }

    private void AddSubject()
    {
        var s = _cards.AddSubject(Prompt("New subject name"));
        _out.WriteLine($"Subject '{s.Name}' added.");
    }

    private void RenameSubject()
    {
        var subject = ChooseSubject();
        if (subject == null) return;
        _cards.RenameSubject(subject.Id, Prompt($"New name for '{subject.Name}'"));
        _out.WriteLine("Subject renamed.");
    }

    private void DeleteSubject()
    {
        var subject = ChooseSubject();
        if (subject == null) return;
        int count = _cards.GetCards(subject.Id).Count;
        if (!ReadYesNo($"Delete '{subject.Name}' and its {count} card(s)?")) { _out.WriteLine("Cancelled."); return; }
        _cards.DeleteSubject(subject.Id);
        _out.WriteLine("Subject deleted.");
    }

    /// <summary>Shows a numbered list and returns the chosen subject, or null if cancelled/none exist.</summary>
    private Subject? ChooseSubject()
    {
        var subjects = _cards.Subjects;
        if (subjects.Count == 0) { _out.WriteLine("No subjects yet. Add one first."); return null; }
        for (int i = 0; i < subjects.Count; i++) _out.WriteLine($"  {i + 1}. {subjects[i].Name}");
        int choice = ReadInt("Choose a subject (0 to cancel)", 0, subjects.Count);
        return choice == 0 ? null : subjects[choice - 1];
    }

    // ================= Flashcards =================
    private void CardsMenu()
    {
        while (true)
        {
            _out.WriteLine();
            _out.WriteLine("FLASHCARDS");
            _out.WriteLine("  1. List cards in a subject");
            _out.WriteLine("  2. Add card");
            _out.WriteLine("  3. Edit card");
            _out.WriteLine("  4. Delete card");
            _out.WriteLine("  5. Search cards");
            _out.WriteLine("  0. Back");
            switch (ReadInt("Choose an option", 0, 5))
            {
                case 1: SafeRun(ListCards); break;
                case 2: SafeRun(AddCard); break;
                case 3: SafeRun(EditCard); break;
                case 4: SafeRun(DeleteCard); break;
                case 5: SafeRun(SearchCards); break;
                case 0: return;
            }
        }
    }

    private void PrintCard(Flashcard c) =>
        _out.WriteLine($"  [ID {c.Id}] Q: {c.Question}\n           A: {c.Answer}   (right {c.TimesCorrect}, wrong {c.TimesWrong})");

    private void ListCards()
    {
        var subject = ChooseSubject();
        if (subject == null) return;
        var cards = _cards.GetCards(subject.Id);
        if (cards.Count == 0) { _out.WriteLine($"'{subject.Name}' has no cards yet."); return; }
        _out.WriteLine($"Cards in '{subject.Name}':");
        foreach (var c in cards) PrintCard(c);
    }

    private void AddCard()
    {
        var subject = ChooseSubject();
        if (subject == null) return;
        var q = Prompt("Question");
        var a = Prompt("Answer");
        var card = _cards.AddCard(subject.Id, q, a);
        _out.WriteLine($"Card added to '{subject.Name}' (ID {card.Id}).");
    }

    /// <summary>Lists a subject's cards and asks for a card ID. Returns null if cancelled or invalid.</summary>
    private Flashcard? ChooseCard()
    {
        var subject = ChooseSubject();
        if (subject == null) return null;
        var cards = _cards.GetCards(subject.Id);
        if (cards.Count == 0) { _out.WriteLine($"'{subject.Name}' has no cards yet."); return null; }
        foreach (var c in cards) PrintCard(c);
        var text = Prompt("Enter the card ID (or press Enter to cancel)");
        if (text.Length == 0) return null;
        if (!int.TryParse(text, out int id) || cards.All(c => c.Id != id))
        {
            _out.WriteLine("No card in this subject has that ID.");
            return null;
        }
        return cards.First(c => c.Id == id);
    }

    private void EditCard()
    {
        var card = ChooseCard();
        if (card == null) return;
        var q = Prompt("New question (Enter keeps current)");
        var a = Prompt("New answer (Enter keeps current)");
        _cards.UpdateCard(card.Id, q.Length == 0 ? card.Question : q, a.Length == 0 ? card.Answer : a);
        _out.WriteLine("Card updated.");
    }

    private void DeleteCard()
    {
        var card = ChooseCard();
        if (card == null) return;
        if (!ReadYesNo($"Delete card '{card.Question}'?")) { _out.WriteLine("Cancelled."); return; }
        _cards.DeleteCard(card.Id);
        _out.WriteLine("Card deleted.");
    }

    private void SearchCards()
    {
        var found = _cards.Search(Prompt("Search text"));
        if (found.Count == 0) { _out.WriteLine("No matching cards found."); return; }
        _out.WriteLine($"{found.Count} match(es):");
        foreach (var c in found)
        {
            _out.WriteLine($"  Subject: {_cards.GetSubject(c.SubjectId)?.Name}");
            PrintCard(c);
        }
    }

    // ================= Study / Quiz =================
    private void Study()
    {
        var subject = ChooseSubject();
        if (subject == null) return;
        int available = _cards.GetCards(subject.Id).Count;
        if (available == 0) { _out.WriteLine($"'{subject.Name}' has no cards to study. Add some first."); return; }

        int count = ReadInt($"How many questions? ({available} available)", 1, available);
        var session = _quiz.Start(subject.Id, count);

        _out.WriteLine();
        _out.WriteLine($"Quiz: {subject.Name} - {session.Total} question(s). Type /quit to stop early.");
        while (!session.IsComplete)
        {
            _out.WriteLine();
            _out.WriteLine($"Question {session.Position + 1} of {session.Total}: {session.Current.Question}");
            var answer = Prompt("Your answer");
            if (answer.Equals("/quit", StringComparison.OrdinalIgnoreCase)) break;

            bool correct = session.CheckAnswer(answer);
            if (correct)
            {
                _out.WriteLine("Correct!");
            }
            else
            {
                _out.WriteLine($"Incorrect. Correct answer: {session.Current.Answer}");
                // Typed answers can be worded differently, so let the learner mark their own answer right.
                correct = ReadYesNo("Was your answer actually right (worded differently)?");
            }
            session.Record(correct);
        }

        var result = _quiz.Finish(session);
        if (result == null) { _out.WriteLine("No questions answered - nothing saved."); return; }

        string pct = result.Percent.ToString("0.#", CultureInfo.InvariantCulture);
        _out.WriteLine();
        _out.WriteLine("----- QUIZ RESULT -----");
        _out.WriteLine($"Subject: {result.SubjectName}");
        _out.WriteLine($"Score: {result.Correct} / {result.Total} ({pct}%)");
        _out.WriteLine(result.Percent >= 80 ? "Excellent work!" :
                       result.Percent >= 50 ? "Good effort - keep practising." :
                                              "Keep studying - you will improve!");
    }

    // ================= Progress =================
    private void ShowProgress()
    {
        var stats = _cards.GetSubjectStats();
        if (stats.Count == 0) { _out.WriteLine("No subjects yet - nothing to show."); return; }

        _out.WriteLine();
        _out.WriteLine("PROGRESS BY SUBJECT");
        foreach (var s in stats)
            _out.WriteLine($"  {s.Subject.Name}: {s.CardCount} card(s), {s.Attempts} answer(s) given, " +
                           $"accuracy {s.AccuracyPercent.ToString("0.#", CultureInfo.InvariantCulture)}%");

        var results = _cards.Results.Take(10).ToList();
        _out.WriteLine();
        if (results.Count == 0) { _out.WriteLine("No quizzes taken yet."); return; }
        _out.WriteLine("RECENT QUIZZES (latest first)");
        foreach (var r in results)
            _out.WriteLine($"  {r.TakenAt:yyyy-MM-dd HH:mm}  {r.SubjectName}: {r.Correct}/{r.Total} " +
                           $"({r.Percent.ToString("0.#", CultureInfo.InvariantCulture)}%)");
    }

    private void LoadSamples()
    {
        int added = _cards.SeedSampleData();
        _out.WriteLine(added == 0 ? "Sample data is already loaded." : $"Sample data loaded: {added} card(s) added.");
    }

    // ================= Input helpers =================
    private string Prompt(string text)
    {
        _out.Write($"{text}: ");
        var line = _in.ReadLine();
        if (line == null) throw new InputEndedException();
        return line.Trim();
    }

    /// <summary>Keeps asking until the user types a whole number inside [min, max].</summary>
    private int ReadInt(string text, int min, int max)
    {
        while (true)
        {
            var s = Prompt($"{text} [{min}-{max}]");
            if (int.TryParse(s, out int n) && n >= min && n <= max) return n;
            _out.WriteLine($"Invalid input. Please enter a number from {min} to {max}.");
        }
    }

    private bool ReadYesNo(string text)
    {
        while (true)
        {
            var s = Prompt($"{text} (y/n)").ToLowerInvariant();
            if (s is "y" or "yes") return true;
            if (s is "n" or "no") return false;
            _out.WriteLine("Please answer y or n.");
        }
    }
}
