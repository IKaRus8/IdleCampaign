"""Проверка рабочего плана, навигации по планам и передачи записей."""

import os
import posixpath
import re
import subprocess
from functools import partial
from urllib.parse import unquote, urlsplit


PLAN = "work/PLAN.md"
INDEX = "work/README.md"
TEMPLATE = ".codex/agent-system/templates/PLAN.md"
JOURNALS = ("QUESTIONS.md", "TASK-CANDIDATES.md", "NOTES.md")
PLAN_SECTIONS = (
    "Состояние", "Задача", "Preflight", "Решение до кода", "Шаги",
    "Решения", "Вопросы и находки", "Изменения плана", "Проверки", "Передача",
)
STEP = r"P[1-9][0-9]*"
STEP_ROW = rf"- \[(?P<done> |x)\]\s+(?P<id>{STEP})"
DECISION_ROW = r"- (?P<id>D[1-9][0-9]*)"
FINDING_ROW = r"- (?P<id>[QF][1-9][0-9]*)"
NOTE = r"N-[0-9]{3,}"
PLAN_FILE = re.compile(r"work/PLAN(?:-[^/]+)?\.md")
EMPTY = "—"
PLACEHOLDER = re.compile(r"<[^<>:/]+>|\.{2,}|…|(?:TODO|TBD)(?:\s*:.*)?|заполнить", re.I)
ANGLE_PLACEHOLDER = re.compile(r"(?<![\w`])<[^\W_][\w -]*>(?!`)")
HEADING = re.compile(r"^(#{1,6})[ \t]+(.+?)\s*$")
FENCE = re.compile(r"^ {0,3}(`{3,}|~{3,})(.*)$")
LINK = re.compile(r"\[[^\]]*\]\(\s*(?:<([^>]+)>|([^\s)]+))(?:\s+[^)]*)?\)")


def has_text(value):
    plain = value.strip(" \t`")
    return bool(re.search(r"[^\W_]", plain)) and not (
        PLACEHOLDER.fullmatch(plain) or ANGLE_PLACEHOLDER.search(value)
    )


def markdown_lines(text):
    """Отдаёт строки вне комментариев и блоков кода."""
    text = re.sub(r"<!--.*?(?:-->|$)", "", text, flags=re.S)
    fence = ""
    for line in text.splitlines():
        match = FENCE.fullmatch(line)
        if match and not fence:
            fence = match[1]
        elif match and match[1].startswith(fence) and not match[2].strip():
            fence = ""
        elif not fence:
            yield line


def markdown_sections(lines):
    headings = [
        (index, match[1], match[2])
        for index, line in enumerate(lines)
        if (match := HEADING.fullmatch(line)) and len(match[1]) <= 2
    ]
    for index, (start, level, title) in enumerate(headings):
        stop = headings[index + 1][0] if index + 1 < len(headings) else len(lines)
        if level == "##":
            yield title, lines[start + 1:stop]


def fields(lines, names, section, error):
    values = {}
    for line in filter(str.strip, lines):
        name, _, value = line.strip().partition(":")
        if name not in names or name in values:
            error(f"{section}: лишняя или повторная строка {line}")
        else:
            values[name] = value.strip()
    for name in names:
        if name not in values or not values[name]:
            error(f"{section}: требуется значение «{name}»")
        elif name not in ("Статус", "Сейчас") and not has_text(values[name]):
            error(f"{section}: заполните «{name}»")
    return values


def rows(lines, key, columns, section, error):
    ids = set()
    for line in filter(str.strip, lines):
        head, *values = (cell.strip() for cell in line.split("|"))
        match = re.fullmatch(key, head)
        if len(values) != columns or not match or not all(values):
            error(f"{section}: неверная строка {line}")
            continue
        row_id = match["id"]
        if row_id in ids:
            error(f"{section}: повторяется {row_id}")
            continue
        ids.add(row_id)
        yield match, values


def check_steps(lines, checks, error):
    steps = {}
    for row, (action, criteria, evidence) in rows(
        lines, STEP_ROW, 3, "Шаги", error
    ):
        step = row["id"]
        done = row["done"] == "x"
        steps[step] = (done, action, criteria)
        if not has_text(action) or not has_text(criteria):
            error(f"{step}: нужны действие с автором и критерий приёмки")
        if evidence == EMPTY and not done:
            continue
        points_to_checks = re.fullmatch(
            r"(?:см\.?\s+)?(?:`?## Проверки`?|«Проверки»|\[Проверки\]\(#проверки\))",
            evidence,
            re.I,
        )
        if not has_text(evidence) or (points_to_checks and not checks):
            error(f"{step}: укажите фактический итог или заполните «Проверки»")
    if not steps:
        error("Шаги: нужен хотя бы один шаг")
    return steps


def check_decisions(lines, closing, error):
    for row, (author, choice, reason, status) in rows(
        lines, DECISION_ROW, 4, "Решения", error
    ):
        decision = row["id"]
        if author not in ("пользователь", "агент", "правило"):
            error(f"{decision}: допустимый автор — «пользователь», «агент» или «правило»")
        if not has_text(choice) or not has_text(reason):
            error(f"{decision}: нужны выбор и основание")
        if status not in ("сообщено", "ожидает"):
            error(f"{decision}: ожидается «сообщено» или «ожидает»")
        elif closing and status != "сообщено":
            error(f"{decision}: до закрытия сообщите о решении")


def check_transfer(record, outcome, task, journals, error):
    targets = JOURNALS[:1] if record.startswith("Q") else JOURNALS[1:]
    filename, separator, note = outcome.partition("#")
    if filename not in targets or not separator or not re.fullmatch(NOTE, note):
        error(f"{record}: адрес передачи должен иметь вид {' или '.join(targets)}#N-123")
        return

    if note not in journals or journals[note][0] != filename:
        error(f"{record}: нет заголовка {outcome}")
    else:
        lines = [line.strip() for line in journals[note][1]]
        if f"Источник: {task}/{record}" not in lines:
            error(f"{record}: в {outcome} требуется строка «Источник: {task}/{record}»")
        if not any(has_text(line) for line in lines
                   if not line.startswith("Источник:") and not HEADING.fullmatch(line)):
            error(f"{record}: в {outcome} нужно содержание перенесённой записи")


def check_findings(lines, pending, task, journals, closing, error):
    blocked = set()
    for row, (status, context, blockers, outcome) in rows(
        lines, FINDING_ROW, 4, "Вопросы и находки", error
    ):
        record = row["id"]
        if not has_text(context):
            error(f"{record}: нужны контекст и ответственный")
        if status == "открыто":
            if closing:
                error(f"{record}: до закрытия разберите открытую запись")
            if outcome != EMPTY:
                error(f"{record}: итог открытой записи должен быть «—»")
            if blockers != EMPTY:
                references = [part.strip() for part in blockers.split(",")]
                if len(set(references)) != len(references):
                    error(f"{record}: повторяется блокируемый шаг")
                for step in references:
                    if step not in pending:
                        error(f"{record}: блокируемый шаг {step!r} должен существовать и быть незавершён")
                    else:
                        blocked.add(step)
        elif status in ("закрыто", "передано"):
            if blockers != EMPTY:
                error(f"{record}: у {status!r} записи не должно быть блокируемых шагов")
            if status == "передано":
                check_transfer(record, outcome, task, journals, error)
            elif not has_text(outcome):
                error(f"{record}: укажите итог закрытой записи")
        else:
            error(f"{record}: ожидается «открыто», «закрыто» или «передано»")
    return blocked


def plan_id(lines):
    title = next((line for line in lines if line.strip()), "")
    match = re.fullmatch(r"# ([\w-]+) · (.+)", title.strip())
    return match[1] if match and has_text(match[2]) else ""


def plan_document(text, error):
    lines = list(markdown_lines(text))
    task = plan_id(lines)
    if not task:
        error("ожидается заголовок «# ID · Название»")
    sections = {}
    for name, body in markdown_sections(lines):
        if name in sections:
            error(f"повторяется раздел {name}")
        else:
            sections[name] = body
    return task, sections


def section_ids(sections, section, key):
    return {
        match["id"]
        for line in sections.get(section, [])
        if (match := re.fullmatch(key, line.partition("|")[0].strip()))
    }


def check_retained_ids(sections, previous, error):
    origin, old_sections = previous
    for section, key in (("Решения", DECISION_ROW), ("Вопросы и находки", FINDING_ROW)):
        missing = section_ids(old_sections, section, key) - section_ids(sections, section, key)
        for record in sorted(missing):
            error(f"{record}: восстановите ID записи из {origin} в разделе «{section}»")

    removed = section_ids(old_sections, "Шаги", STEP_ROW) - section_ids(sections, "Шаги", STEP_ROW)
    changes = "\n".join(sections.get("Изменения плана", []))
    mentioned = set(re.findall(rf"\b{STEP}\b", changes))
    for step in sorted(removed - mentioned):
        error(f"{step}: укажите изменение шага из {origin} в разделе «Изменения плана»")


def check_plan(text, path, journals, errors, *, closing=False, template=False, example=None,
               previous_plan=None):
    def error(message):
        errors.append(f"{path}: {message}")

    task, sections = plan_document(text, error)
    if task and previous_plan is not None:
        try:
            previous = previous_plan(task)
        except (ValueError, OSError) as exc:
            error(f"невозможно проверить сохранённую версию: {exc}")
        else:
            if previous is not None:
                check_retained_ids(sections, previous, error)
    if not template and task == "ID":
        error("замените ID шаблона идентификатором задачи")
    for name in PLAN_SECTIONS:
        if name not in sections and (template or name != "Решение до кода"):
            error(f"нет раздела {name}")
    if "Решение до кода" in sections and not any(map(has_text, sections["Решение до кода"])):
        error("заполните «Решение до кода» или уберите раздел для задачи без кода")

    state = fields(sections.get("Состояние", []), ("Статус", "Сейчас", "Далее", "Ревизия"),
                   "Состояние", error)
    goal = fields(sections.get("Задача", []), ("Проблема", "Цель", "Границы", "Критерии"),
                  "Задача", error)
    preflight = {line.strip() for line in sections.get("Preflight", []) if has_text(line)}
    if not preflight:
        error("заполните Preflight")
    checks = any(map(has_text, sections.get("Проверки", [])))
    steps = check_steps(sections.get("Шаги", []), checks, error)
    check_decisions(sections.get("Решения", []), closing, error)
    pending = {step for step, (done, _, _) in steps.items() if not done}
    blocked = check_findings(sections.get("Вопросы и находки", []), pending, task,
                             journals, closing, error)
    status, current = state.get("Статус"), state.get("Сейчас")
    if status not in ("в работе", "ожидание", "готово"):
        error("Статус: ожидается «в работе», «ожидание» или «готово»")
    elif status == "готово":
        if current != EMPTY or pending:
            error("при статусе «готово» все шаги должны быть выполнены, Сейчас: —")
    elif current not in pending:
        error("Сейчас: укажите один существующий незавершённый шаг")
    elif (status == "ожидание") != (current in blocked):
        error("статус «ожидание» применяется, когда открытая запись блокирует текущий шаг")

    if closing:
        if status != "готово":
            error("до закрытия нужен статус «готово»")
        if not checks:
            error("до закрытия заполните «Проверки»")
        if not any(map(has_text, sections.get("Передача", []))):
            error("до закрытия заполните «Передача»")

    values = {field: {value} for field, value in goal.items()}
    for field in ("Далее", "Ревизия"):
        values[field] = {state[field]} if field in state else set()
    values["Preflight"] = preflight
    for section in ("Решение до кода", "Проверки", "Передача"):
        values[section] = {line.strip() for line in sections.get(section, []) if has_text(line)}
    values["действие шага"] = {action for _, action, _ in steps.values()}
    values["критерий приёмки шага"] = {criteria for _, _, criteria in steps.values()}
    if example:
        for field, entries in values.items():
            if entries & example.get(field, set()):
                error(f"«{field}»: замените текст учебного примера данными задачи")
    return values


def project_path(root, path):
    """Возвращает путь внутри проекта с учётом символических ссылок."""
    root = root.resolve()
    try:
        resolved = (root / path).resolve()
    except RuntimeError as exc:
        raise ValueError(f"не удалось разрешить путь {path}") from exc
    if not resolved.is_relative_to(root):
        raise ValueError(f"путь выходит за пределы каталога: {path}")
    return resolved


def read_text(root, path, errors, *, optional=False):
    try:
        return project_path(root, path).read_text(encoding="utf-8-sig")
    except FileNotFoundError:
        if not optional:
            errors.append(f"{path}: нет файла")
    except (OSError, ValueError) as exc:
        errors.append(f"{path}: {exc}")
    return None


def read_git(root, *args, missing_status=None):
    result = subprocess.run(
        ["git", *args], cwd=root, capture_output=True, check=False,
        env={key: value for key, value in os.environ.items() if not key.upper().startswith("GIT_")},
    )
    if result.returncode == missing_status and not result.stderr:
        return None
    if result.returncode:
        detail = result.stderr.decode("utf-8", errors="replace").strip()
        raise ValueError(f"git {' '.join(args)}: {detail}")
    return result.stdout.decode("utf-8-sig")


def local_links(path, text, errors):
    """Обычные Markdown-ссылки на файлы. Произвольные якоря не проверяем."""
    targets = set()
    for line in markdown_lines(text):
        if line.expandtabs(4).startswith("    "):
            continue  # Код с отступом, в том числе с табуляцией.
        prose = re.sub(r"(`+).*?\1", "", line)
        for quoted, bare in LINK.findall(prose):
            link = quoted or bare
            try:
                url = urlsplit(link)
                if url.scheme in ("http", "https", "mailto") or link.startswith("#"):
                    continue
                dest = unquote(url.path, errors="strict")
                if not dest or url.scheme or url.netloc or "\\" in dest or ":" in dest:
                    raise ValueError("ожидается проектный путь")
                if dest.startswith("/"):
                    target = posixpath.normpath(dest.lstrip("/"))
                else:
                    target = posixpath.normpath(posixpath.join(posixpath.dirname(path), dest))
                if target == ".." or target.startswith("../"):
                    raise ValueError("путь выходит за пределы проекта")
                targets.add(target)
            except ValueError as exc:
                errors.append(f"{path}: неверная ссылка «{link}» — {exc}")
    return targets


def check_links(path, text, is_file, errors, *, required=()):
    targets = local_links(path, text, errors)
    for target in sorted(targets):
        try:
            if not is_file(target):
                errors.append(f"{path}: ссылка указывает на отсутствующий {target}")
        except (OSError, ValueError) as exc:
            errors.append(f"{path}: {target}: {exc}")
    for target in required:
        if target not in targets:
            errors.append(f"{path}: нет ссылки на {target}")
    return targets


def work_entries(root, revision):
    """Ограничиваем чтение снимка областью work, включая старый архив."""
    tree = read_git(root, "ls-tree", "-rtz", "--full-tree", revision, "--", "work")
    paths = {}
    for entry in filter(None, tree.split("\0")):
        metadata, path = entry.split("\t", 1)
        mode, kind, object_id = metadata.split()
        # Символическая ссылка в Git тоже blob, но текстом плана не является.
        paths[path] = object_id if kind == "blob" and mode.startswith("100") else None
    return paths


def read_saved_plan(root, revision, task, *, label=None):
    if not (root / ".git").exists():
        return None
    commit = read_git(root, "rev-parse", "--verify", "--quiet", f"{revision}^{{commit}}",
                      missing_status=1)
    if not commit:
        if read_git(root, "rev-parse", "--is-shallow-repository").strip() == "true":
            raise ValueError(f"для сравнения нужна полная история до {label or revision}")
        return None

    matches = []
    for path, blob in work_entries(root, commit.strip()).items():
        if not blob or not PLAN_FILE.fullmatch(path):
            continue
        text = read_git(root, "cat-file", "blob", blob)
        saved_task, sections = plan_document(text, lambda _: None)
        if saved_task == task:
            matches.append((f"{label or revision}:{path}", sections))
    if len(matches) > 1:
        locations = ", ".join(path for path, _ in matches)
        raise ValueError(f"у задачи {task} несколько сохранённых планов: {locations}")
    return matches[0] if matches else None


def check_work_documents(read, is_file, paths, errors, *, active):
    """Диск и Git используют один разбор индекса и один ряд номеров журналов."""
    index = read(INDEX)
    sections = dict(markdown_sections(list(markdown_lines(index))))
    if not any(line.strip() for line in sections.get("Архив", [])):
        errors.append(f"{INDEX}: отсутствует или пуст раздел «Архив»")
    if not any(re.match(r"^# +\S", line) for line in markdown_lines(index)):
        errors.append(f"{INDEX}: нет заголовка первого уровня")
    links = check_links(INDEX, index, is_file, errors)
    if active is not None and PLAN not in links:
        errors.append(f"{INDEX}: нужна ссылка на активный {PLAN}")
    if active is None and PLAN in links:
        errors.append(f"{INDEX}: без активного плана уберите ссылку на {PLAN}")

    # Одинаковое правило на диске и в обоих снимках. Исторические архивы в поиск не входят.
    tasks = {}
    if active is not None:
        tasks[plan_id(markdown_lines(active))] = PLAN
    for path in sorted(paths):
        if path == PLAN or not PLAN_FILE.fullmatch(path):
            continue
        if path not in links:
            errors.append(f"{INDEX}: нужна ссылка на отложенный план {path}")
        task = plan_id(markdown_lines(read(path)))
        if not task:
            errors.append(f"{path}: ожидается заголовок «# ID · Название»")
        elif task in tasks:
            errors.append(f"у задачи {task} несколько планов: {tasks[task]}, {path}")
        else:
            tasks[task] = path

    journals = {}
    for name in JOURNALS:
        path = f"work/{name}"
        text = read(path)
        lines = list(markdown_lines(text))
        if not any(re.match(r"^# +\S", line) for line in lines):
            errors.append(f"{path}: нет заголовка первого уровня")
        check_links(path, text, is_file, errors)
        for heading, body in markdown_sections(lines):
            if match := re.fullmatch(rf"({NOTE})(?: — \S.*)?", heading):
                note = match[1]
                if note in journals:
                    other = journals[note][0]
                    errors.append(f"{path}: неоднозначный номер {note} в журналах work/{other} и {path}")
                journals[note] = (name, body)
    return links, journals


def snapshot_documents(root, revision, paths, label, errors, *, active):
    def read(path):
        if not paths.get(path):
            errors.append(f"{label}:{path}: нет файла")
            return ""
        return read_git(root, "cat-file", "blob", paths[path])

    def is_file(path):
        if path.startswith("work/"):
            return bool(paths.get(path))
        # Проверяем конкретную цель ссылки вне work, без обхода Assets.
        entry = read_git(root, "ls-tree", "-z", "--full-tree", revision, "--", f":(literal){path}")
        return entry.startswith("100")

    problems = []
    result = check_work_documents(read, is_file, paths, problems, active=active)
    for problem in problems:
        # Пути в снимке имеют вид HEAD:work/..., общие ошибки относятся ко всему снимку.
        prefix = f"{label}:" if problem.startswith("work/") else f"{label}: "
        errors.append(prefix + problem)
    return result


def check_closed_plan(root, example, errors):
    if not (root / ".git").exists():
        errors.append("--closed-plan: в рабочей копии нет .git")
        return
    try:
        head = read_git(root, "rev-parse", "--verify", "HEAD^{commit}").strip()
        paths = work_entries(root, head)
        before = work_entries(root, f"{head}^")
        if not before.get(PLAN):
            errors.append(f"HEAD^: нет готового {PLAN}")
            return
        plan = read_git(root, "cat-file", "blob", before[PLAN])
        old_links, old_journals = snapshot_documents(
            root, f"{head}^", before, "HEAD^", errors, active=plan)
        previous = partial(read_saved_plan, root, f"{head}^^", label="HEAD^^")
        check_plan(plan, "HEAD^:" + PLAN, old_journals, errors, closing=True, example=example,
                   previous_plan=previous)

        if PLAN in paths:
            errors.append(f"HEAD: после закрытия {PLAN} должен отсутствовать")
        links, journals = snapshot_documents(root, head, paths, "HEAD", errors, active=None)
        journal_paths = {f"work/{name}" for name in JOURNALS}
        for path, blob in before.items():
            if not blob or path == PLAN:
                continue
            if path in journal_paths or PLAN_FILE.fullmatch(path) or path.startswith("work/archive/"):
                if paths.get(path) != blob:
                    errors.append(f"HEAD: сохраните {path} из HEAD^ без изменений")
                if path in old_links and path not in links:
                    errors.append(f"HEAD:{INDEX}: сохраните ссылку на {path} из HEAD^")

        # В итоговом коммите обязаны сохраниться адрес, источник и содержание каждой передачи.
        task, sections = plan_document(plan, lambda _: None)
        findings = sections.get("Вопросы и находки", [])
        for row, (status, _, _, outcome) in rows(findings, FINDING_ROW, 4, "", lambda _: None):
            if status == "передано":
                check_transfer(row["id"], outcome, task, journals,
                               lambda message: errors.append(f"HEAD^:{PLAN}: {message} (HEAD)"))
    except (OSError, ValueError) as exc:
        errors.append(f"--closed-plan: {exc}")


def check_plan_files(root, mode, errors):
    def is_file(path):
        return project_path(root, path).is_file()

    template = read_text(root, TEMPLATE, errors)
    example = None
    if template is not None:
        check_links(TEMPLATE, template, is_file, errors)
        example = check_plan(template, TEMPLATE, {}, errors, template=True)

    if mode == "closed-plan":
        check_closed_plan(root, example, errors)
        return

    paths = set()
    try:
        for path in project_path(root, "work").iterdir():
            label = f"work/{path.name}"
            if project_path(root, label).is_dir():
                if label != "work/archive":
                    errors.append(f"Недопустимая папка {label}")
            else:
                paths.add(label)
    except (OSError, ValueError) as exc:
        errors.append(f"work: {exc}")

    def read(path):
        return read_text(root, path, errors) or ""

    plan = read_text(root, PLAN, errors, optional=mode is None)
    _, journals = check_work_documents(read, is_file, paths, errors, active=plan)
    if plan is not None:
        previous = None
        if mode in ("require-plan", "close-plan"):
            previous = partial(read_saved_plan, root, "HEAD")
        check_plan(plan, PLAN, journals, errors, closing=mode == "close-plan", example=example,
                   previous_plan=previous)
