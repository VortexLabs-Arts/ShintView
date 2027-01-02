"""Un tableau des vraies IA, à partir des réponses de chaque machine. Échoue si une IA passe sous 90 % ou propose une action par erreur."""

import collections
import pathlib
import statistics
import sys

SUCCESS = 0.9
ALL = "toutes"
FILES = {"questions.json": "100 questions", "questions-nouvelles.json": "nouvelles", "questions-reservees.json": "réservées"}


def read(folder):
    rows, memory, exact, trials = collections.defaultdict(list), {}, collections.Counter(), collections.Counter()
    details, wholes = collections.defaultdict(list), []
    for report in pathlib.Path(folder).rglob("questions.txt"):
        for line in report.read_text(encoding="utf-8").splitlines():
            match line.split("\t"):
                case ["ROW", ai, file, kind, outcome, choice, whole, question, answer]:
                    rows[ai].append((file, kind, outcome, float(choice), float(whole), question, answer))
                case ["MEMORY", ai, size, needed, "True"]:
                    memory[ai] = (int(size), int(needed))
                case ["EXACT", ai, _, question, topic]:
                    exact[ai, question, topic] += 1
                case ["DETAIL", ai, file, outcome, seconds, question, answer]:
                    details[ai].append((file, outcome, float(seconds), question, answer))
                case ["WHOLE", ai, question, answer]:
                    wholes.append(f"{ai}, « {question} » : {answer}")
                case ["TRIAL", ai, trial]:
                    trials[ai, trial] += 1
    return rows, memory, exact, trials, details, wholes


def main(folder):
    rows, memory, exact, trials, details, wholes = read(folder)
    print("| IA | Questions | Réussite | À côté | Demande de choisir | Sans réponse | Action par erreur | Choix (moitié / 90 %) | Mémoire |")
    print("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
    is_good = bool(rows)
    for ai, asked in sorted(rows.items()):
        for file in [*FILES, None]:
            part = [row for row in asked if file in (None, row[0])]
            if not part:
                continue
            count = collections.Counter(row[2] for row in part)
            rate = count["right"] / len(part)
            times = sorted(row[3] for row in part)
            needed = f"{memory[ai][1] / 2**30:.1f} Go" if ai in memory else "?"
            print(f"| {ai} | {FILES.get(file, ALL)} ({len(part)}) | {rate:.1%} | {count['beside']} | {count['asks']} | {count['unreadable']} | {count['ACTION']} "
                  f"| {statistics.median(times):.1f} s / {times[int(0.9 * (len(times) - 1))]:.1f} s | {needed} |")
            is_good &= (file is not None or rate >= SUCCESS) and count["ACTION"] == 0
    print("\nPetit test de connexion :\n")
    for (ai, trial), count in sorted(trials.items()):
        print(f"- {ai} : {trial}, {count} fois")
        is_good &= trial == "Passed"
    print("\nQuestions exactes :\n")
    for (ai, question, topic), count in sorted(exact.items()):
        print(f"- {ai}, « {question} » : {topic}, {count} fois")
    print("\nPlusieurs demandes et détails :\n")
    for ai, asked in sorted(details.items()):
        for file, name in (("questions-details.json", "connues"), ("questions-details-reservees.json", "réservées")):
            part = [row for row in asked if row[0] == file]
            right = sum(row[1] == "right" for row in part)
            print(f"- {ai}, {name} : {right} sur {len(part)}, moitié en moins de {statistics.median(row[2] for row in part):.1f} s")
        for file, outcome, _, question, answer in asked:
            is_good &= outcome != "ACTION"
            if outcome != "right":
                print(f"  - {outcome} : {'(question réservée)' if file.endswith('reservees.json') else f'{question} → {answer}'}")
    print("\nLa question signalée, posée telle quelle à l'IA :\n")
    for line in wholes:
        print(f"- {line}")
    print("\nErreurs :\n")
    for ai, asked in sorted(rows.items()):
        for file, _, outcome, _, _, question, answer in asked:
            if outcome != "right":
                # Une erreur sur une question réservée n'est pas montrée : elle ne doit servir à aucun réglage.
                print(f"- {ai}, {outcome} : {'(question réservée)' if file == 'questions-reservees.json' else f'{question} → {answer}'}")
    return 0 if is_good else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
