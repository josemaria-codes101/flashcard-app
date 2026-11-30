using System.Diagnostics;
using System.Text;
using FlashcardApp.Data;
using FlashcardApp.Models;
using FlashcardApp.Services;
using FlashcardApp.UI;

// Lightweight, dependency-free test runner (no NuGet needed).
// Each test has: ID, level, description, input, expected output and an action that returns the ACTUAL output.
// A test passes when actual == expected. Results are printed and written to test-results.csv.

var cases = new List<TestCase>();
void Add(string id, string level, string desc, string input, string expected, Func<string> run) =>
    cases.Add(new TestCase(id, level, desc, input, expected, run));

// ---------- helpers ----------
string Temp() => Path.Combine(Path.GetTempPath(), "flashcard_test_" + Guid.NewGuid().ToString("N") + ".json");
FlashcardService NewService(string? path = null) => new(new JsonDataStorage(path ?? Temp()));
string Error(Action a)
{
    try { a(); return "No exception"; }
    catch (ValidationException ex) { return "ValidationException: " + ex.Message; }
}
string Has(string output, string text) =>
    output.Contains(text, StringComparison.Ordinal) ? $"Output contains \"{text}\"" : $"Output MISSING \"{text}\"";
string Expect(string text) => $"Output contains \"{text}\"";

/// Runs the whole UI with scripted keyboard input. shuffle=false => quiz cards come in creation order.
string Ui(string path, params string[] lines)
{
    var svc = NewService(path);
    var output = new StringWriter();
    new ConsoleUi(svc, new QuizService(svc, shuffle: false),
                  new StringReader(string.Join("\n", lines) + "\n"), output).Run();
    return output.ToString();
}
string SeededPath() { var p = Temp(); NewService(p).SeedSampleData(); return p; }

// =====================================================================
// UNIT TESTS (single methods / classes, no file or UI involved)
// =====================================================================
Add("UT-01", "Unit", "Add subject trims spaces", "AddSubject(\"  Biology  \")", "Biology",
    () => NewService().AddSubject("  Biology  ").Name);
Add("UT-02", "Unit", "Reject empty subject name", "AddSubject(\"   \")", "ValidationException: Subject name cannot be empty.",
    () => Error(() => NewService().AddSubject("   ")));
Add("UT-03", "Unit", "Reject duplicate subject (case-insensitive)", "Add \"Maths\" then \"MATHS\"",
    "ValidationException: A subject named 'MATHS' already exists.",
    () => { var s = NewService(); s.AddSubject("Maths"); return Error(() => s.AddSubject("MATHS")); });
Add("UT-04", "Unit", "Reject subject name over 40 characters", "AddSubject(41 x 'a')",
    "ValidationException: Subject name cannot be longer than 40 characters.",
    () => Error(() => NewService().AddSubject(new string('a', 41))));
Add("UT-05", "Unit", "Reject empty question", "AddCard(subject, \"\", \"A\")", "ValidationException: Question cannot be empty.",
    () => { var s = NewService(); var sub = s.AddSubject("X"); return Error(() => s.AddCard(sub.Id, "", "A")); });
Add("UT-06", "Unit", "Reject empty answer", "AddCard(subject, \"Q\", \"  \")", "ValidationException: Answer cannot be empty.",
    () => { var s = NewService(); var sub = s.AddSubject("X"); return Error(() => s.AddCard(sub.Id, "Q", "  ")); });
Add("UT-07", "Unit", "Reject card for unknown subject", "AddCard(999, \"Q\", \"A\")", "ValidationException: Subject not found.",
    () => Error(() => NewService().AddCard(999, "Q", "A")));
Add("UT-08", "Unit", "Reject duplicate question in same subject", "Add \"2+2?\" twice (different case)",
    "ValidationException: That question already exists in this subject.",
    () => { var s = NewService(); var sub = s.AddSubject("X"); s.AddCard(sub.Id, "2+2?", "4"); return Error(() => s.AddCard(sub.Id, "2+2?".ToLower(), "4")); });
Add("UT-09", "Unit", "Same question allowed in a different subject", "Add \"Q\" to subjects A and B", "2 cards",
    () => { var s = NewService(); var a = s.AddSubject("A"); var b = s.AddSubject("B"); s.AddCard(a.Id, "Q", "1"); s.AddCard(b.Id, "Q", "2"); return $"{s.TotalCards} cards"; });
Add("UT-10", "Unit", "Update card changes question and answer", "UpdateCard(id, \"New Q\", \"New A\")", "New Q / New A",
    () => { var s = NewService(); var sub = s.AddSubject("X"); var c = s.AddCard(sub.Id, "Old", "Old"); s.UpdateCard(c.Id, "New Q", "New A"); var u = s.GetCard(c.Id)!; return $"{u.Question} / {u.Answer}"; });
Add("UT-11", "Unit", "Delete card removes it", "DeleteCard(id)", "0 cards",
    () => { var s = NewService(); var sub = s.AddSubject("X"); var c = s.AddCard(sub.Id, "Q", "A"); s.DeleteCard(c.Id); return $"{s.TotalCards} cards"; });
Add("UT-12", "Unit", "Delete unknown card is rejected", "DeleteCard(12345)", "ValidationException: Card not found.",
    () => Error(() => NewService().DeleteCard(12345)));
Add("UT-13", "Unit", "Deleting a subject removes its cards", "Subject with 2 cards deleted", "removed 2, 0 cards left",
    () => { var s = NewService(); var sub = s.AddSubject("X"); s.AddCard(sub.Id, "Q1", "A"); s.AddCard(sub.Id, "Q2", "A"); int r = s.DeleteSubject(sub.Id); return $"removed {r}, {s.TotalCards} cards left"; });
Add("UT-14", "Unit", "Rename subject to an existing name is rejected", "Rename B to \"a\"",
    "ValidationException: A subject named 'a' already exists.",
    () => { var s = NewService(); s.AddSubject("A"); var b = s.AddSubject("B"); return Error(() => s.RenameSubject(b.Id, "a")); });
Add("UT-15", "Unit", "Search is case-insensitive over question and answer", "Search \"MITO\" and \"dna\"", "1 and 1",
    () => { var s = NewService(); s.SeedSampleData(); return $"{s.Search("MITO").Count} and {s.Search("dna").Count}"; });
Add("UT-16", "Unit", "Search with empty text is rejected", "Search(\"\")", "ValidationException: Search text cannot be empty.",
    () => Error(() => NewService().Search("")));
Add("UT-17", "Unit", "Answer matching ignores case and extra spaces", "\"  photo   SYNTHESIS \" vs \"Photo synthesis\"", "True",
    () => QuizSession.AnswersMatch("Photo synthesis", "  photo   SYNTHESIS ").ToString());
Add("UT-18", "Unit", "Answer matching rejects a different answer", "\"Nucleus\" vs \"Mitochondria\"", "False",
    () => QuizSession.AnswersMatch("Mitochondria", "Nucleus").ToString());
Add("UT-19", "Unit", "Score percentage 3 of 4", "Correct=3, Total=4", "75",
    () => new QuizResult { Correct = 3, Total = 4 }.Percent.ToString());
Add("UT-20", "Unit", "Score percentage with zero questions", "Correct=0, Total=0", "0",
    () => new QuizResult { Correct = 0, Total = 0 }.Percent.ToString());
Add("UT-21", "Unit", "Quiz cannot start on subject without cards", "Start(emptySubject)",
    "ValidationException: This subject has no flashcards to study.",
    () => { var s = NewService(); var sub = s.AddSubject("Empty"); return Error(() => new QuizService(s).Start(sub.Id)); });
Add("UT-22", "Unit", "Quiz rejects question count above available", "Start(subject with 3 cards, 5)",
    "ValidationException: Number of questions must be between 1 and 3.",
    () => { var s = NewService(); s.SeedSampleData(); var id = s.Subjects[0].Id; return Error(() => new QuizService(s).Start(id, 5)); });
Add("UT-23", "Unit", "Quiz session scoring (2 right, 1 wrong)", "Record(true), Record(false), Record(true)", "2 of 3, complete=True",
    () =>
    {
        var s = NewService(); s.SeedSampleData(); var q = new QuizService(s, shuffle: false).Start(s.Subjects[0].Id);
        q.Record(true); q.Record(false); q.Record(true);
        return $"{q.CorrectCount} of {q.Total}, complete={q.IsComplete}";
    });
Add("UT-24", "Unit", "Shuffled quiz uses every card exactly once", "Start(3 cards) shuffled", "3 distinct cards",
    () =>
    {
        var s = NewService(); s.SeedSampleData(); var q = new QuizService(s, new Random(7)).Start(s.Subjects[0].Id);
        var ids = new List<int>(); while (!q.IsComplete) { ids.Add(q.Current.Id); q.Record(true); }
        return $"{ids.Distinct().Count()} distinct cards";
    });

// =====================================================================
// INTEGRATION TESTS (services + JSON storage working together)
// =====================================================================
Add("IT-01", "Integration", "Data survives save and reload", "Add subject+card, create a new service on same file", "Biology:1 card",
    () => { var p = Temp(); var s = NewService(p); var sub = s.AddSubject("Biology"); s.AddCard(sub.Id, "Q", "A"); var r = NewService(p); return $"{r.Subjects[0].Name}:{r.GetCards(r.Subjects[0].Id).Count} card"; });
Add("IT-02", "Integration", "Corrupted data file is recovered, not a crash", "File contains \"{{ not json\"", "0 subjects, backup file created=True",
    () => { var p = Temp(); File.WriteAllText(p, "{{ not json"); var s = NewService(p); return $"{s.Subjects.Count} subjects, backup file created={File.Exists(p + ".corrupt")}"; });
Add("IT-03", "Integration", "Finishing a quiz updates card stats and saves result", "2 answers: 1 right, 1 wrong, then reload", "result 1/2, saved results=1, card stats 1+1",
    () =>
    {
        var p = Temp(); var s = NewService(p); s.SeedSampleData();
        var quiz = new QuizService(s, shuffle: false); var sub = s.Subjects[0];
        var session = quiz.Start(sub.Id, 2); session.Record(true); session.Record(false);
        var res = quiz.Finish(session)!;
        var r = NewService(p); var cards = r.GetCards(sub.Id);
        return $"result {res.Correct}/{res.Total}, saved results={r.Results.Count}, card stats {cards.Sum(c => c.TimesCorrect)}+{cards.Sum(c => c.TimesWrong)}";
    });
Add("IT-04", "Integration", "Quiz stopped before any answer saves nothing", "Start then Finish with no answers", "null, 0 results",
    () => { var s = NewService(); s.SeedSampleData(); var q = new QuizService(s); var ses = q.Start(s.Subjects[0].Id); var r = q.Finish(ses); return $"{(r == null ? "null" : "result")}, {s.Results.Count} results"; });
Add("IT-05", "Integration", "IDs keep increasing after reload (no reuse)", "Add card, delete it, reload, add card", "new id greater than old id=True",
    () => { var p = Temp(); var s = NewService(p); var sub = s.AddSubject("X"); var c1 = s.AddCard(sub.Id, "Q1", "A"); s.DeleteCard(c1.Id); var r = NewService(p); var c2 = r.AddCard(sub.Id, "Q2", "A"); return $"new id greater than old id={c2.Id > c1.Id}"; });
Add("IT-06", "Integration", "Quiz history is kept after subject deletion", "Take quiz, delete subject, reload", "1 result named Biology, 0 subjects",
    () =>
    {
        var p = Temp(); var s = NewService(p); s.SeedSampleData(); var quiz = new QuizService(s, shuffle: false);
        var bio = s.Subjects.First(x => x.Name == "Biology"); var ses = quiz.Start(bio.Id, 1); ses.Record(true); quiz.Finish(ses);
        s.DeleteSubject(bio.Id); var r = NewService(p);
        return $"{r.Results.Count} result named {r.Results[0].SubjectName}, {r.Subjects.Count(x => x.Name == "Biology")} subjects".Replace("0 subjects", "0 subjects");
    });
Add("IT-07", "Integration", "Loading sample data twice does not duplicate", "SeedSampleData() twice", "9 then 0 (total 9)",
    () => { var s = NewService(); int a = s.SeedSampleData(); int b = s.SeedSampleData(); return $"{a} then {b} (total {s.TotalCards})"; });

// =====================================================================
// SYSTEM TESTS (whole program driven through the console UI)
// =====================================================================
Add("ST-01", "System", "Add subject and card through menus, then list", "1,2,Biology,0,2,2,1,\"What is DNA?\",\"Genetic material\",1,1,0,0",
    Expect("[ID 2] Q: What is DNA?"),
    () => Has(Ui(Temp(), "1", "2", "Biology", "0", "2", "2", "1", "What is DNA?", "Genetic material", "1", "1", "0", "0"), "[ID 2] Q: What is DNA?"));
Add("ST-02", "System", "Invalid menu input (letters, out of range) re-prompts", "\"abc\", \"9\", \"0\"",
    Expect("Invalid input. Please enter a number from 0 to 5."),
    () => Has(Ui(Temp(), "abc", "9", "0"), "Invalid input. Please enter a number from 0 to 5."));
Add("ST-03", "System", "Quiz with all correct answers scores 100%", "3,1,3,mitochondria,DNA,\"  photosynthesis \"",
    Expect("Score: 3 / 3 (100%)"),
    () => Has(Ui(SeededPath(), "3", "1", "3", "mitochondria", "DNA", "  photosynthesis ", "0"), "Score: 3 / 3 (100%)"));
Add("ST-04", "System", "Wrong answer shows the correct answer and scores 0%", "3,1,1,\"wrong\",n",
    Expect("Incorrect. Correct answer: Mitochondria"),
    () => Has(Ui(SeededPath(), "3", "1", "1", "wrong", "n", "0"), "Incorrect. Correct answer: Mitochondria"));
Add("ST-05", "System", "Zero-score result is reported", "3,1,1,\"wrong\",n", Expect("Score: 0 / 1 (0%)"),
    () => Has(Ui(SeededPath(), "3", "1", "1", "wrong", "n", "0"), "Score: 0 / 1 (0%)"));
Add("ST-06", "System", "Learner can override a wrongly marked answer", "3,1,1,\"The mitochondrion\",y", Expect("Score: 1 / 1 (100%)"),
    () => Has(Ui(SeededPath(), "3", "1", "1", "The mitochondrion", "y", "0"), "Score: 1 / 1 (100%)"));
Add("ST-07", "System", "Quitting a quiz early saves only answered questions", "3,1,3,DNA,/quit", Expect("Score: 1 / 1 (100%)"),
    () => Has(Ui(SeededPath(), "3", "1", "3", "Mitochondria", "/quit", "0"), "Score: 1 / 1 (100%)"));
Add("ST-08", "System", "Quitting immediately saves nothing", "3,1,3,/quit", Expect("No questions answered - nothing saved."),
    () => Has(Ui(SeededPath(), "3", "1", "3", "/quit", "0"), "No questions answered - nothing saved."));
Add("ST-09", "System", "Duplicate question shows friendly error (no crash)", "add same question twice",
    Expect("Error: That question already exists in this subject."),
    () => Has(Ui(SeededPath(), "2", "2", "1", "What is the powerhouse of the cell?", "Mitochondria", "0", "0"), "Error: That question already exists in this subject."));
Add("ST-10", "System", "Studying with no subjects shows a message", "3", Expect("No subjects yet. Add one first."),
    () => Has(Ui(Temp(), "3", "0"), "No subjects yet. Add one first."));
Add("ST-11", "System", "Empty subject name shows error", "1,2,\"\"", Expect("Error: Subject name cannot be empty."),
    () => Has(Ui(Temp(), "1", "2", "", "0", "0"), "Error: Subject name cannot be empty."));
Add("ST-12", "System", "Delete subject asks for confirmation and can be cancelled", "1,4,1,n", Expect("Cancelled."),
    () => Has(Ui(SeededPath(), "1", "4", "1", "n", "0", "0"), "Cancelled."));
Add("ST-13", "System", "Edit card: Enter keeps current value", "2,3,1,3,\"\",\"Deoxyribonucleic acid\",1,1,0,0", Expect("A: Deoxyribonucleic acid"),
    () => { var p = SeededPath(); var o = Ui(p, "2", "3", "1", "3", "", "Deoxyribonucleic acid", "1", "1", "0", "0"); return Has(o, "A: Deoxyribonucleic acid"); });
Add("ST-14", "System", "Search finds a card from the menu", "2,5,\"photo\"", Expect("1 match(es):"),
    () => Has(Ui(SeededPath(), "2", "5", "photo", "0", "0"), "1 match(es):"));
Add("ST-15", "System", "Search with no result is handled", "2,5,\"zzzz\"", Expect("No matching cards found."),
    () => Has(Ui(SeededPath(), "2", "5", "zzzz", "0", "0"), "No matching cards found."));
Add("ST-16", "System", "Progress screen shows accuracy after a quiz", "quiz then 4", Expect("Biology: 3 card(s), 1 answer(s) given, accuracy 100%"),
    () => Has(Ui(SeededPath(), "3", "1", "1", "Mitochondria", "4", "0"), "Biology: 3 card(s), 1 answer(s) given, accuracy 100%"));
Add("ST-17", "System", "Data persists between two program runs", "run 1 adds subject, run 2 lists", Expect("1. Physics"),
    () => { var p = Temp(); Ui(p, "1", "2", "Physics", "0", "0"); return Has(Ui(p, "1", "1", "0", "0"), "1. Physics"); });
Add("ST-18", "System", "Program exits cleanly if input ends unexpectedly", "(no input)", Expect("(Input ended - exiting.)"),
    () => { var svc = NewService(); var o = new StringWriter(); new ConsoleUi(svc, new QuizService(svc), new StringReader(""), o).Run(); return Has(o.ToString(), "(Input ended - exiting.)"); });

// =====================================================================
// NON-FUNCTIONAL TEST (performance requirement NFR-02)
// =====================================================================
Add("NF-01", "System", "1,000 cards: reload + search each finish in under 1 second", "1000 cards, reload, search \"card 999\"", "reload+search under 1000 ms, 1 match",
    () =>
    {
        var p = Temp(); var s = NewService(p); var sub = s.AddSubject("Big");
        for (int i = 0; i < 1000; i++) s.AddCard(sub.Id, $"Question card {i}?", $"Answer {i}");
        var sw = Stopwatch.StartNew(); var r = NewService(p); int n = r.Search("card 999").Count; sw.Stop();
        return $"reload+search {(sw.ElapsedMilliseconds < 1000 ? "under" : "OVER")} 1000 ms, {n} match";
    });

// =====================================================================
// ACCEPTANCE TESTS (user-level scenarios mapped to the stakeholder needs)
// =====================================================================
Add("AT-01", "Acceptance", "Learner organises cards by subject (create subject, add card, see it listed)", "Scenario script A",
    "Subject and card both visible",
    () => { var o = Ui(Temp(), "1", "2", "Geography", "0", "2", "2", "1", "Capital of Nigeria?", "Abuja", "1", "1", "0", "0");
            return o.Contains("Subject 'Geography' added.") && o.Contains("Q: Capital of Nigeria?") ? "Subject and card both visible" : "Missing"; });
Add("AT-02", "Acceptance", "Learner tests knowledge and sees a score with feedback", "Scenario script B", "Score and encouragement shown",
    () => { var o = Ui(SeededPath(), "3", "2", "3", "abstract", "dictionary", "wrong", "n", "0");
            return o.Contains("Score: 2 / 3 (66.7%)") && o.Contains("Good effort") ? "Score and encouragement shown" : "Missing: " + o; });
Add("AT-03", "Acceptance", "Learner reviews progress history after studying", "Scenario script C", "History line for a quiz is shown",
    () => { var o = Ui(SeededPath(), "3", "3", "1", "56", "4", "0"); return o.Contains("RECENT QUIZZES") && o.Contains("Mathematics: 1/1 (100%)") ? "History line for a quiz is shown" : "Missing"; });
Add("AT-04", "Acceptance", "Learner can fix a mistake in a card and remove an obsolete card", "Scenario script D", "Edited and deleted",
    () => { var p = SeededPath(); var o = Ui(p, "2", "3", "1", "4", "", "Photosynthesis (plants)", "4", "1", "3", "y", "0", "0"); var r = NewService(p);
            var bio = r.Subjects.First(s => s.Name == "Biology"); var cards = r.GetCards(bio.Id);
            return cards.Count == 2 && cards.Any(c => c.Answer == "Photosynthesis (plants)") ? "Edited and deleted" : "Failed"; });

// ---------- run ----------
var sb = new StringBuilder("ID,Level,Description,Input,Expected,Actual,Result\n");
int passed = 0;
Console.WriteLine($"{"ID",-7}{"Level",-13}{"Result",-7}Description");
Console.WriteLine(new string('-', 90));
foreach (var c in cases)
{
    string actual;
    try { actual = c.Run(); } catch (Exception ex) { actual = "Unhandled exception: " + ex.GetType().Name + " " + ex.Message; }
    bool ok = actual == c.Expected;
    if (ok) passed++;
    Console.WriteLine($"{c.Id,-7}{c.Level,-13}{(ok ? "PASS" : "FAIL"),-7}{c.Description}");
    if (!ok) Console.WriteLine($"        expected: {c.Expected}\n        actual:   {actual}");
    string Q(string s) => "\"" + s.Replace("\"", "\"\"").Replace("\n", " ") + "\"";
    sb.AppendLine(string.Join(",", Q(c.Id), Q(c.Level), Q(c.Description), Q(c.Input), Q(c.Expected), Q(actual), ok ? "PASS" : "FAIL"));
}
Console.WriteLine(new string('-', 90));
Console.WriteLine($"{passed} of {cases.Count} tests passed.");
File.WriteAllText(args.Length > 0 ? args[0] : "test-results.csv", sb.ToString());
return passed == cases.Count ? 0 : 1;

record TestCase(string Id, string Level, string Description, string Input, string Expected, Func<string> Run);
