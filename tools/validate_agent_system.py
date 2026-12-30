"""Локальная проверка инструкций IdleCampaign и рабочих планов, Python 3.11+."""

import argparse
import json
import re
import sys
import tomllib
from pathlib import Path

from validate_plan import (
    TEMPLATE as PLAN, check_links, check_plan_files, markdown_lines, markdown_sections,
    project_path, read_text,
)

ROOT = Path(__file__).resolve().parents[1]
SKILL = ".agents/skills/project-engineering/SKILL.md"
GIT_SKILL = ".agents/skills/idle-git/SKILL.md"
WORKFLOW_SKILL = ".agents/skills/idle-workflow/SKILL.md"
WORKFLOW = ".codex/agent-system/WORKFLOW.md"
SCENARIOS = ".codex/agent-system/scenarios.md"
PROJECT = ".codex/agent-system/PROJECT.md"
PROJECT_TEMPLATE = ".codex/agent-system/templates/PROJECT.md"
REVIEW_SKILL = ".agents/skills/code-reviewer/SKILL.md"
REVIEW_METHOD = ".agents/skills/code-reviewer/references/review-method.md"
TASK = ".codex/agent-system/templates/agent-task.md"
ROLES = ("product_designer", "ux_ui_designer", "software_architect",
         "developer", "code_reviewer", "qa_engineer", "technical_writer")
PROFILES = {f".codex/agents/{role}.toml": role for role in ROLES}
ROLE_SKILLS = {role: f".agents/skills/{role.replace('_', '-')}/SKILL.md" for role in ROLES}
ROLE_SKILLS["developer"] = ".agents/skills/developer-agent/SKILL.md"
HEADINGS = {
    "AGENTS.md": (),
    PROJECT: (),
    PROJECT_TEMPLATE: (),
    REVIEW_METHOD: (),
    SKILL: ("Карта проекта", "Проверка агентской системы"),
    GIT_SKILL: (),
    WORKFLOW_SKILL: (),
    WORKFLOW: ("Маршруты", "Подготовка", "Исполнение", "Выбор модели", "Приёмка",
               "Git и доставка", "Сопровождение PR", "Итоговый отчёт"),
    SCENARIOS: ("Запросы и критерии",),
    TASK: ("Ответ агента",),
}
REQUIRED_LINKS = {
    "AGENTS.md": (WORKFLOW, PROJECT, SKILL, GIT_SKILL, WORKFLOW_SKILL, "work/README.md"),
    WORKFLOW: (PLAN, TASK, SCENARIOS),
    REVIEW_SKILL: (REVIEW_METHOD,),
}
ROUTES = {
    "Изменить продуктовые правила": "product_designer",
    "Изменить UX": "ux_ui_designer",
    "Изменить публичный контракт": "software_architect до кода",
    "Изменить код": "developer → code_reviewer",
    "Изменить пользовательский сценарий":
        "назначить qa_engineer при подготовке, провести приёмку после реализации и ревью",
    "Обновить документацию": "technical_writer",
    "Провести отдельный аудит": "code_reviewer, только чтение",
}
MODEL_PAIRS = {
    "Главный чат": ("gpt-6.3-astra", "high"),
    "Поиск и повтор известной проверки": ("gpt-6.2-sol", "medium"),
    "Штатная работа": ("gpt-6.2-sol", "high"),
    "Сложная работа и критическое ревью": ("gpt-6.2-sol", "xhigh"),
    "Открытый вопрос с существенным риском": ("gpt-6.3-astra", "high"),
}
WORKFLOW_RULES = {
    "Исполнение": {
        "spawn_agent": ('Явно передай model, reasoning_effort и fork_turns="none"',),
        "Смена модели или уровня": ("Новый агент",),
        "Независимые поручения": ("Параллельно при свободных слотах и раздельной записи",),
        "Обмен между агентами": ("Только через оркестратора",),
        "Unity": ("Один владелец проверки на рабочую копию",),
    },
    "Git и доставка": {
        "Принятая часть": ("Коммит в ветке задачи",),
        "Реализация карточки IC": ("Push ветки и PR в dev",),
        "Карточка с PR": ("Review до слияния",),
        "Merge или прямой push в dev": ("Отдельное разрешение владельца",),
    },
    "Сопровождение PR": {
        "GitHub Codex review": ("Обязательно для PR",),
        "Нет применимого ревью": ("Запроси @codex review",),
        "Проверка замечаний": ("Сводка и комментарии к строкам на проверенном SHA",),
        "После публикации": ("Дождись проверок и ревью",),
        "Сбой или 30 минут без прогресса": ("Сообщи блокер, статус и ссылку на PR",),
        "Повторный запрос": ("Сравни head и base, укажи основание",),
        "Существенный дефект": ("Исправление, повтор проверок и ревью нового SHA",),
    },
    "Итоговый отчёт": {
        "Изменения кода": ("Реальные фрагменты или diff со ссылками на строки",),
        "Обоснование": ("Выбор решения и его последствия",),
        "Объём разбора": ("Один фрагмент для малой правки, иначе 2–4",),
        "Локальная передача": ("Покажи код и до публикации",),
    },
}
REQUIRED_PROBES = {str(number) for number in range(1, 19)}
PROBE_LAUNCH_TERMS = ("spawn_agent", "model", "reasoning_effort", 'fork_turns="none"')

ROLE = re.compile(r"\b[a-zA-Z_]\w*\b")
SKILL_NAME = r"[a-z0-9]+(?:-[a-z0-9]+)*"
SKILL_LINK = re.compile(r"[\w./\\:%-]*SKILL\.md(?:\.[\w.-]+|[\w/\\%#-]\S*)?")
TABLE_ROW = re.compile(r" {0,3}\|([^|\t]+)\|([^|\t]+)\| *")
TABLE_DIVIDER = re.compile(r":?-{3,}:?")
POLICY_ROW = re.compile(r" {0,3}\|(.+)\| *")
INLINE_CODE = re.compile(r"`([^`]+)`")
SKILL_FIELDS = {"name", "description"}
BARE_INDICATORS = tuple("'[]{},&*!>|#%@`")
BARE_NON_TEXT = re.compile(
    r"~|null|true|false|[+-]?(?:0o[0-7]+|0x[0-9a-f]+|"
    r"(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:e[+-]?[0-9]+)?|\.inf|\.nan)",
    re.I,
)


def scalar(text):
    """Читает однострочный скаляр из поддерживаемого поднабора YAML 1.2."""
    if not text.startswith((" ", "\t")):
        raise ValueError("после имени поля нужен пробел")
    value = text.strip()
    if value.startswith('"'):
        decoded, end = json.JSONDecoder().raw_decode(value)
        if value[end:] and not re.fullmatch(r"[ \t]+#.*", value[end:]):
            raise ValueError("после значения допустим только комментарий")
        if "\r" in decoded or "\n" in decoded:
            raise ValueError("нужно однострочное текстовое значение")
        return decoded
    if quoted := re.fullmatch(r"'((?:[^']|'')*)'(?:[ \t]+#.*)?", value):
        return quoted[1].replace("''", "'")
    value = re.split(r"\s+#", value, maxsplit=1)[0]
    if (value.startswith(BARE_INDICATORS)
            or re.search(r"(?:^[-?]|:)(?:[ \t]|$)", value)
            or BARE_NON_TEXT.fullmatch(value)):
        raise ValueError("нужно однострочное текстовое значение")
    return value


def check_skill_header(text, name, path, errors):
    lines = text.splitlines()
    if not lines or lines[0].rstrip() != "---":
        errors.append(f"{path}: ожидается шапка между строками «---»")
        return
    end = next((index for index in range(1, len(lines)) if lines[index].rstrip() == "---"), None)
    if end is None:
        errors.append(f"{path}: шапка должна завершаться строкой «---»")
        return
    metadata = {}
    key = ""
    for line in lines[1:end]:
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        if line[0].isspace():
            if key in SKILL_FIELDS:
                errors.append(f"{path}: поле {key} должно занимать одну строку")
            continue
        key, separator, value = line.partition(":")
        if not separator or key not in SKILL_FIELDS:
            continue
        if key in metadata:
            errors.append(f"{path}: поле {key} указано повторно")
            continue
        try:
            metadata[key] = scalar(value)
        except ValueError:
            metadata[key] = ""
    if metadata.get("name") != name or len(name) > 64 or not re.fullmatch(SKILL_NAME, name):
        errors.append(f"{path}: name должен совпадать с именем папки (name: {name})")
    if not metadata.get("description", "").strip():
        errors.append(f"{path}: требуется однострочное текстовое поле description")


def check_profiles(root, skills, errors):
    labels = set(PROFILES)
    try:
        folder = project_path(root, ".codex/agents")
        labels.update(f".codex/agents/{p.name}" for p in folder.glob("*.toml"))
    except (OSError, ValueError) as exc:
        errors.append(f".codex/agents: {exc}")
    names = set()
    for path in sorted(labels):
        text = read_text(root, path, errors)
        if text is None:
            continue
        try:
            profile = tomllib.loads(text)
        except tomllib.TOMLDecodeError as exc:
            errors.append(f"{path}: ошибка TOML — {exc}")
            continue
        role = Path(path).stem
        if profile.get("name") != role:
            errors.append(f"{path}: ожидается name = {role}")
        else:
            names.add(role)
        for key in ("description", "developer_instructions"):
            value = profile.get(key)
            if not isinstance(value, str) or not value.strip():
                errors.append(f"{path}: требуется текстовое поле {key}")
        instructions = profile.get("developer_instructions")
        if not isinstance(instructions, str):
            continue
        links = set(SKILL_LINK.findall(instructions))
        if not links:
            errors.append(f"{path}: укажите путь .agents/skills/<name>/SKILL.md")
        if role in ROLE_SKILLS:
            for missing in sorted({SKILL, ROLE_SKILLS[role]} - links):
                errors.append(f"{path}: в developer_instructions нужен путь {missing}")
        for missing in sorted(links - skills):
            errors.append(f"{path}: нет доступного файла {missing}")
    return names


def skill_paths(root, errors):
    paths = {SKILL, GIT_SKILL, WORKFLOW_SKILL, *ROLE_SKILLS.values()}
    try:
        folder = project_path(root, ".agents/skills")
        for child in folder.iterdir():
            if not child.name.startswith(".") and project_path(folder, child.name).is_dir():
                paths.add(f".agents/skills/{child.name}/SKILL.md")
    except (OSError, ValueError) as exc:
        errors.append(f".agents/skills: {exc}")
    return paths


def check_routes(lines, profiles, errors):
    table = [(number, line) for number, line in enumerate(lines) if "|" in line]
    size = len(ROUTES) + 2
    if len(table) != size or table[-1][0] - table[0][0] + 1 != size:
        errors.append(f"{WORKFLOW}: в «Маршрутах» нужна одна таблица с заголовком и семью строками")
    if len(table) < 2:
        return
    matches = [TABLE_ROW.fullmatch(line) for _, line in table]
    if not all(matches):
        errors.append(f"{WORKFLOW}: нужны два столбца, до трёх начальных пробелов и без табуляции")
        return
    cells = [tuple(cell.strip() for cell in match.groups()) for match in matches]
    header, divider, *data = cells
    if not all(header) or not all(TABLE_DIVIDER.fullmatch(cell) for cell in divider):
        errors.append(f"{WORKFLOW}: нужен заголовок и разделитель из двух столбцов")
    for topic, order in data:
        missing = set(ROLE.findall(order)) - profiles
        if missing:
            errors.append(f"{WORKFLOW}: «{topic}»: нет профиля {', '.join(sorted(missing))}")
    for marker, expected in ROUTES.items():
        orders = [" ".join(order.split()) for topic, order in data
                  if re.match(rf"{re.escape(marker)}\b", topic)]
        if orders != [expected]:
            errors.append(f"{WORKFLOW}: нужен один маршрут «{marker}» → {expected}")


def table_rows(path, title, lines, columns, errors):
    location = f"{path}: «{title}»"
    table = [(index, line) for index, line in enumerate(lines)
             if line.lstrip().startswith("|")]
    if len(table) < 2 or table[-1][0] - table[0][0] + 1 != len(table):
        errors.append(f"{location}: нужна одна таблица с заголовком {' | '.join(columns)}")
        return None

    rows = []
    for _, line in table:
        match = POLICY_ROW.fullmatch(line)
        if not match:
            errors.append(f"{location}: неверный формат строки таблицы")
            return None
        cells = tuple(" ".join(INLINE_CODE.sub(r"\1", cell).split())
                      for cell in match[1].split("|"))
        if len(cells) != len(columns) or not all(cells):
            errors.append(f"{location}: нужно {len(columns)} непустых столбца")
            return None
        rows.append(cells)
    header, divider, *data = rows
    if header != columns or not all(TABLE_DIVIDER.fullmatch(cell) for cell in divider):
        errors.append(f"{location}: нужен заголовок {' | '.join(columns)} и разделитель")
        return None
    return data


def check_rule_table(title, sections, columns, expected, errors):
    rows = table_rows(WORKFLOW, title, sections.get(title, []), columns, errors)
    if rows is None:
        return
    location = f"{WORKFLOW}: «{title}»"
    seen = set()
    for key, *values in rows:
        if key in seen:
            errors.append(f"{location}: строка «{key}» повторяется")
        elif key not in expected:
            errors.append(f"{location}: неизвестное правило «{key}»")
        elif tuple(values) != expected[key]:
            errors.append(f"{location}: для «{key}» ожидается {' | '.join(expected[key])}")
        seen.add(key)
    for key in expected:
        if key not in seen:
            errors.append(f"{location}: нужна строка «{key}»")


def check_scenarios(lines, errors):
    title = "Запросы и критерии"
    rows = table_rows(SCENARIOS, title, lines, ("№", "Запрос", "Что проверить"), errors)
    if rows is None:
        return
    location = f"{SCENARIOS}: «{title}»"
    seen = set()
    for number, _, evidence in rows:
        if not re.fullmatch(r"[1-9][0-9]*", number):
            errors.append(f"{location}: нужен положительный номер пробы вместо «{number}»")
        elif number in seen:
            errors.append(f"{location}: проба {number} повторяется")
        seen.add(number)
        if number == "14":
            if "История подтверждает фактический вызов" not in evidence:
                errors.append(f"{location}: для пробы 14 нужно подтвердить фактический вызов по истории")
            for term in PROBE_LAUNCH_TERMS:
                if not re.search(rf"(?<!\w){re.escape(term)}(?!\w)", evidence):
                    errors.append(f"{location}: для пробы 14 в критерии запуска нужен {term}")
    missing = REQUIRED_PROBES - seen
    if missing:
        errors.append(f"{location}: отсутствуют обязательные пробы {', '.join(sorted(missing, key=int))}")


def check_document(root, path, text, profiles, errors):
    lines = list(markdown_lines(text))
    if (path in HEADINGS or path in ROLE_SKILLS.values()) and not any(
            re.match(r"^# +\S", line) for line in lines):
        errors.append(f"{path}: нет заголовка первого уровня")
    sections = {}
    for title, body in markdown_sections(lines):
        if title in sections and title in HEADINGS.get(path, ()):
            errors.append(f"{path}: повторяется раздел «{title}»")
        sections[title] = body
    for title in HEADINGS.get(path, ()):
        if not any(line.strip() for line in sections.get(title, [])):
            errors.append(f"{path}: отсутствует или пуст раздел «{title}»")
    if path == WORKFLOW:
        check_routes(sections.get("Маршруты", []), profiles, errors)
        if "QA, назначь отдельного агента" not in "\n".join(sections.get("Подготовка", [])):
            errors.append(f"{path}: нет назначения QA при подготовке")
        acceptance = "\n".join(sections.get("Приёмка", []))
        if not re.search(r"отдельного ревьюера.*После реализации и ревью QA", acceptance, re.S):
            errors.append(f"{path}: итоговая приёмка QA должна следовать за независимым ревью")
        check_rule_table("Выбор модели", sections, ("Работа", "model", "reasoning_effort"),
                         MODEL_PAIRS, errors)
        for title, rules in WORKFLOW_RULES.items():
            check_rule_table(title, sections, ("Условие", "Действие"), rules, errors)
    elif path == SCENARIOS:
        check_scenarios(sections.get("Запросы и критерии", []), errors)
    check_links(path, text, lambda dest: project_path(root, dest).is_file(), errors,
                required=REQUIRED_LINKS.get(path, ()))


def validate(root, *, plan_mode=None):
    errors = []
    skills = skill_paths(root, errors)
    profiles = check_profiles(root, skills, errors)
    for path in sorted(skills | set(HEADINGS)):
        text = read_text(root, path, errors)
        if text is None:
            continue
        if path in skills:
            check_skill_header(text, Path(path).parent.name, path, errors)
        check_document(root, path, text, profiles, errors)
    check_plan_files(root, plan_mode, errors)
    return errors


def main(root, argv=()):
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--require-plan", dest="plan_mode", action="store_const", const="require-plan",
                       help="потребовать действующий work/PLAN.md")
    modes.add_argument("--close-plan", dest="plan_mode", action="store_const", const="close-plan",
                       help="проверить готовность действующего плана к закрытию")
    modes.add_argument("--closed-plan", dest="plan_mode", action="store_const", const="closed-plan",
                       help="проверить готовый снимок в HEAD^ и передачу в HEAD")
    args = parser.parse_args(argv)
    errors = validate(root, plan_mode=args.plan_mode)
    if errors:
        print(*errors, sep="\n", file=sys.stderr)
        return 1
    print("OK — проверены профили, навыки, маршруты, документы и рабочие планы.")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main(ROOT, sys.argv[1:]))
