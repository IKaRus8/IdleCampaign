"""Локальная проверка комплекта инструкций, Python 3.11+."""

import posixpath
import re
import sys
import tomllib
from pathlib import Path
from urllib.parse import unquote

ROOT = Path(__file__).resolve().parents[1]
SKILL = ".agents/skills/project-engineering/SKILL.md"
WORKFLOW = ".codex/agent-system/WORKFLOW.md"
SCENARIOS = ".codex/agent-system/scenarios.md"
PLAN = ".codex/agent-system/templates/PLAN.md"
TASK = ".codex/agent-system/templates/agent-task.md"
ROLES = ("product_designer", "ux_ui_designer", "software_architect",
         "developer", "code_reviewer", "qa_engineer", "technical_writer")
PROFILES = {f".codex/agents/{role}.toml": role for role in ROLES}
HEADINGS = {
    "AGENTS.md": (),
    SKILL: ("Карта проекта", "Проверка агентской системы"),
    WORKFLOW: ("Маршруты", "Подготовка", "Исполнение", "Приёмка", "Git и доставка"),
    SCENARIOS: ("Запросы и критерии",),
    PLAN: ("Preflight", "Решение до кода", "Исполнители и приёмка"),
    TASK: ("Ответ агента",),
    "work/README.md": ("Архив",),
}
REQUIRED_LINKS = {
    "AGENTS.md": (WORKFLOW, SKILL, "work/README.md"),
    WORKFLOW: (PLAN, TASK, SCENARIOS),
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


def check_profile(role, text):
    profile = tomllib.loads(text)
    if profile.get("name") != role:
        yield f"ожидается name = {role}"
    for key in ("description", "developer_instructions"):
        value = profile.get(key)
        if not isinstance(value, str) or not value.strip():
            yield f"{key} должен быть непустой строкой"
    instructions = profile.get("developer_instructions")
    if isinstance(instructions, str):
        paths = set(re.findall(r"[\w./\\-]*SKILL\.md(?![\w/\\-]|\.\w)", instructions))
        if SKILL not in paths:
            yield f"в developer_instructions нужен путь {SKILL}"
        for path in sorted(paths - {SKILL}):
            yield f"неизвестный навык в developer_instructions — {path}"


def check_workflow(sections):
    table = sections.get("Маршруты", "")
    rows = []
    for line in table.splitlines():
        if "|" not in line:
            continue
        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if cells == ["Работа", "Порядок"] or all(re.fullmatch(r":?-{3,}:?", cell) for cell in cells):
            continue
        if len(cells) != 2 or not all(cells):
            yield f"неверная строка маршрута «{line}»"
            continue
        task, order = cells
        rows.append((task, order))
        roles = re.findall(r"\b[a-zA-Z_]\w*\b", order)
        if not roles or any(role not in ROLES for role in roles):
            yield f"маршрут «{task}» содержит роль без профиля «{order}»"
    for action, expected in ROUTES.items():
        if [order for task, order in rows if task.startswith(action)] != [expected]:
            yield f"маршрут «{action}» должен содержать «{expected}»"
    if "QA, назначь отдельного агента" not in sections.get("Подготовка", ""):
        yield "нет назначения QA при подготовке"
    acceptance = sections.get("Приёмка", "")
    if not re.search(r"отдельного ревьюера.*После реализации и ревью QA", acceptance, re.S):
        yield "итоговая приёмка QA должна следовать за независимым ревью"


def check_document(path, text):
    if path == SKILL:
        meta = re.match(r"---\n(.*?)\n---(?:\n|$)", text, re.S)
        fields = meta[1] if meta else ""
        if re.findall(r"^name: *(.*?) *$", fields, re.M) != ["project-engineering"]:
            yield "в метаданных нужен name: project-engineering"
        descriptions = re.findall(r"^description: *(.*?) *$", fields, re.M)
        if len(descriptions) != 1 or not descriptions[0].split("#")[0].strip(" '\""):
            yield "в метаданных нужен description"

    # В комплекте используются заголовки ATX и обычные ссылки вида [текст](путь).
    text = re.sub(r"^(```|~~~).*?^\1", "", text, flags=re.M | re.S)
    if not re.search(r"^# +\S", text, re.M):
        yield "нет заголовка первого уровня"
    parts = re.split(r"^## +(.+?) *$", text, flags=re.M)
    sections = dict(zip(parts[1::2], parts[2::2]))
    for title in HEADINGS[path]:
        if not sections.get(title, "").strip():
            yield f"отсутствует или пуст раздел «{title}»"
    if path == WORKFLOW:
        yield from check_workflow(sections)

    prose = re.sub(r"`[^`\n]*`", "", text)
    targets = set()
    for link in re.findall(r"\[[^\]\n]*\]\(([^)\n]*)\)", prose):
        if link.startswith(("https://", "http://", "mailto:", "#")):
            continue
        dest = unquote(link.split("#")[0])
        target = posixpath.normpath(posixpath.join(posixpath.dirname(path), dest))
        if path == "work/README.md" and target.startswith("work/archive/"):
            continue  # Архив задач не входит в установочный комплект.
        if target not in HEADINGS and target not in PROFILES:
            yield f"неизвестная ссылка «{link}»"
        targets.add(target)
    for required in REQUIRED_LINKS.get(path, ()):
        if required not in targets:
            yield f"нет ссылки на {required}"


def validate(root):
    errors = []
    for path in (*PROFILES, *HEADINGS):
        try:
            text = (root / path).read_text(encoding="utf-8-sig")
            if path in PROFILES:
                issues = check_profile(PROFILES[path], text)
            else:
                issues = check_document(path, text)
            errors.extend(f"{path}: {issue}" for issue in issues)
        except FileNotFoundError:
            errors.append(f"{path}: нет файла")
        except tomllib.TOMLDecodeError as error:
            errors.append(f"{path}: ошибка TOML — {error}")
        except (OSError, UnicodeError) as error:
            errors.append(f"{path}: {error}")
    return errors


def main(root):
    errors = validate(root)
    if errors:
        print(*errors, sep="\n", file=sys.stderr)
        return 1
    print(f"OK — проверено профилей {len(PROFILES)}, документов {len(HEADINGS)}")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main(ROOT))
