"""Интеграционные проверки на временных копиях инструкций и в изолированном Git."""

import io
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

import validate_agent_system as system
from validate_agent_system import validate
from validate_plan import JOURNALS

# Тесты не копируют текущие планы, указатель, архив или записи журналов.
INDEX = """# Рабочие файлы

[Шаблон](../.codex/agent-system/templates/PLAN.md)
[Вопросы](QUESTIONS.md) [Кандидаты](TASK-CANDIDATES.md) [Заметки](NOTES.md)
## Архив

[Образец](archive/old.md)
"""
ACTIVE_LINK = "[Активный план](PLAN.md)\n"
DEFERRED = "work/PLAN-other-later.md"
DEFERRED_LINK = "[Отложенный](PLAN-other-later.md)\n"
ACTIVE_PLAN = """# sample · Проверка рабочего состояния

## Состояние
Статус: в работе
Сейчас: P2
Далее: подтвердить приёмку
Ревизия: a000000, до правок

## Задача
Проблема: при закрытии теряется источник
Цель: сохранить запись
Границы: план и журнал
Критерии: ссылка и источник читаются

## Preflight
Рабочая копия проверена

## Шаги
- [x] P1 | Оркестратор. Сверить базу | Ревизия известна | База сверена
- [ ] P2 | Исполнитель. Проверить передачу | Ссылка открывается | —

## Решения
- D1 | пользователь | Передать запись | Нужен ответ | сообщено

## Вопросы и находки

## Изменения плана

## Проверки

## Передача
"""
READY_PLAN = (
    ACTIVE_PLAN.replace("Статус: в работе", "Статус: готово")
    .replace("Сейчас: P2", "Сейчас: —")
    .replace("- [ ] P2", "- [x] P2")
    .replace("Ссылка открывается | —", "Ссылка открывается | Запись найдена")
    .replace("## Проверки\n", "## Проверки\nСсылка прочитана в итоговом журнале\n")
    .replace("## Передача\n", "## Передача\nРезультат передан на итоговую проверку\n")
)
QUESTION = "- Q1 | передано | Вопрос по критерию | — | QUESTIONS.md#N-123"
QUESTION_ENTRY = "# Вопросы\n## N-123 — Приёмка\nИсточник: sample/Q1\nКак подтвердить результат?\n"


class AgentSystemTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        docs = (*system.PROFILES, *system.HEADINGS, *system.ROLE_SKILLS.values(), system.PLAN)
        for name in docs:
            destination = self.root / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(system.ROOT / name, destination)
        for path in ("PROJECT.md", "ARCHITECTURE.md", "docs/backlog-workflow.md",
                     "README.md", "docs/plugins.md"):
            self.write(path, "# Источник\n")
        self.write("work/README.md", INDEX)
        self.write("work/archive/old.md", "# План в прежнем формате\n")
        for name in JOURNALS:
            self.write(f"work/{name}", "# Записи\n")
        self.workflow = (self.root / system.WORKFLOW).read_text(encoding="utf-8")

    def write(self, path, text):
        file = self.root / path
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(text, encoding="utf-8")
        return file

    def profile(self, name, link=system.SKILL):
        return self.write(f".codex/agents/{name}.toml",
                          f'name = "{name}"\ndescription = "Проверяет задачи."\n'
                          f'developer_instructions = "Прочитай {link}."\n')

    def active(self, text=ACTIVE_PLAN, records=""):
        self.write("work/README.md", INDEX + ACTIVE_LINK)
        return self.write("work/PLAN.md", text.replace(
            "## Вопросы и находки\n", f"## Вопросы и находки\n{records}\n"))

    def replace(self, name, old, new):
        path = self.root / name
        text = path.read_text(encoding="utf-8")
        self.assertIn(old, text)
        path.write_text(text.replace(old, new, 1), encoding="utf-8")

    def table_row(self, text, key):
        matches = [line for line in text.splitlines()
                   if line.lstrip().startswith("|")
                   and line.split("|", 2)[1].replace("`", "").strip() == key]
        self.assertEqual(1, len(matches), key)
        return matches[0]

    def assert_rejected(self, name, reason):
        with redirect_stderr(io.StringIO()) as errors:
            self.assertEqual(system.main(self.root), 1)
        self.assertIn(name, errors.getvalue())
        self.assertIn(reason, errors.getvalue())

    def test_complete_kit_without_active_plan(self):
        self.assertFalse((self.root / "work/PLAN.md").exists())
        with redirect_stdout(io.StringIO()) as output:
            self.assertEqual(system.main(self.root), 0)
        self.assertIn("OK", output.getvalue())

    def test_missing_profile(self):
        name = ".codex/agents/software_architect.toml"
        (self.root / name).unlink()
        self.assert_rejected(name, "нет файла")

    def test_invalid_toml(self):
        name = ".codex/agents/technical_writer.toml"
        self.replace(name, "name =", "name [")
        self.assert_rejected(name, "ошибка TOML")

    def test_wrong_role(self):
        name = ".codex/agents/developer.toml"
        self.replace(name, '"developer"', '"code_reviewer"')
        self.assert_rejected(name, "name = developer")

    def test_empty_description(self):
        name = ".codex/agents/product_designer.toml"
        self.replace(name, "description =", 'description = "  " #')
        self.assert_rejected(name, "description")

    def test_invalid_instructions_type(self):
        name = ".codex/agents/qa_engineer.toml"
        self.replace(name, "developer_instructions =", "developer_instructions = 1\nother =")
        self.assert_rejected(name, "developer_instructions")

    def test_wrong_skill_path(self):
        name = ".codex/agents/ux_ui_designer.toml"
        self.replace(name, system.SKILL, system.SKILL + ".old")
        self.assert_rejected(name, system.SKILL)

    def test_extra_missing_skill(self):
        name = ".codex/agents/developer.toml"
        extra = ".agents/skills/missing/SKILL.md"
        self.replace(name, system.SKILL, f"{system.SKILL} и {extra}")
        self.assert_rejected(name, extra)

    def test_missing_skill(self):
        (self.root / system.SKILL).unlink()
        self.assert_rejected(system.SKILL, "нет файла")

    def test_wrong_skill_name(self):
        self.replace(system.SKILL, "name: project-engineering", "name: unknown")
        self.assert_rejected(system.SKILL, "name: project-engineering")

    def test_missing_skill_description(self):
        self.replace(system.SKILL, "description:", "description: #")
        self.assert_rejected(system.SKILL, "description")

    def test_swapped_roles(self):
        self.replace(system.WORKFLOW, "product_designer", "ux_ui_designer")
        self.assert_rejected(system.WORKFLOW, "product_designer")

    def test_extra_route_without_profile(self):
        separator = "| --- | --- |"
        self.replace(system.WORKFLOW, separator, separator + "\n| Обработать данные | data_engineer |")
        self.assert_rejected(system.WORKFLOW, "data_engineer")

    def test_review_before_development(self):
        self.replace(system.WORKFLOW, "developer → code_reviewer", "code_reviewer → developer")
        self.assert_rejected(system.WORKFLOW, "developer → code_reviewer")

    def test_late_qa_assignment(self):
        self.replace(system.WORKFLOW, "qa_engineer при подготовке", "qa_engineer после реализации")
        self.assert_rejected(system.WORKFLOW, "qa_engineer при подготовке")

    def test_qa_before_review(self):
        self.replace(system.WORKFLOW, "После реализации и ревью QA", "До ревью QA")
        self.assert_rejected(system.WORKFLOW, "итоговая приёмка QA")

    def test_model_table_rejects_changed_missing_and_duplicate_pairs(self):
        search = self.table_row(self.workflow, "Поиск и повтор известной проверки")
        complex_work = self.table_row(self.workflow, "Сложная работа и критическое ревью")
        open_question = self.table_row(self.workflow, "Открытый вопрос с существенным риском")
        cases = (
            (search, search.replace("medium", "high"), "gpt-6.2-sol | medium"),
            (complex_work, complex_work.replace("xhigh", "high"), "gpt-6.2-sol | xhigh"),
            (open_question, open_question.replace("gpt-6.3-astra", "gpt-6.2-sol"),
             "gpt-6.3-astra | high"),
            (open_question + "\n", "", "нужна строка «Открытый вопрос с существенным риском»"),
            (search, search + "\n" + search, "«Поиск и повтор известной проверки» повторяется"),
        )
        for before, after, error in cases:
            with self.subTest(error=error):
                self.assertNotEqual(before, after)
                self.write(system.WORKFLOW, self.workflow.replace(before, after, 1))
                self.assert_rejected(system.WORKFLOW, error)

    def test_workflow_rejects_removed_policy_sections(self):
        lines = self.workflow.splitlines(keepends=True)
        for section in ("Выбор модели", "Сопровождение PR", "Итоговый отчёт"):
            with self.subTest(section=section):
                start = lines.index(f"## {section}\n")
                stop = next((index for index in range(start + 1, len(lines))
                             if lines[index].startswith("## ")), len(lines))
                self.write(system.WORKFLOW, "".join(lines[:start] + lines[stop:]))
                self.assert_rejected(system.WORKFLOW, f"отсутствует или пуст раздел «{section}»")

    def test_policy_tables_reject_weakened_rules(self):
        cases = (
            ("spawn_agent", 'fork_turns="none"', 'fork_turns="all"'),
            ("Смена модели или уровня", "Новый агент", "Продолжи через followup_task"),
            ("Независимые поручения", "Параллельно", "Последовательно"),
            ("Обмен между агентами", "Только через оркестратора", "Напрямую"),
            ("Unity", "Один владелец", "Несколько владельцев"),
            ("Принятая часть", "Коммит", "Ожидание разрешения"),
            ("Реализация карточки IC", "dev", "develop"),
            ("Карточка с PR", "до слияния", "до открытия PR"),
            ("Merge или прямой push в dev", "Отдельное разрешение владельца", "Разрешение из карточки"),
            ("GitHub Codex review", "Обязательно", "По желанию"),
            ("Нет применимого ревью", "@codex review", "@codex status"),
            ("Проверка замечаний", "проверенном SHA", "любом SHA"),
            ("После публикации", "Дождись проверок и ревью", "Переходи к закрытию сразу"),
            ("Сбой или 30 минут без прогресса", "Сообщи блокер, статус и ссылку на PR", "Продолжай ждать"),
            ("Повторный запрос", "head и base", "только head"),
            ("Существенный дефект", "ревью нового SHA", "ревью прежнего SHA"),
            ("Изменения кода", "со ссылками на строки", "из памяти"),
            ("Обоснование", "Выбор решения и его последствия", "Название задачи"),
            ("Объём разбора", "Один фрагмент для малой правки, иначе 2–4", "Краткое описание"),
            ("Локальная передача", "до публикации", "после публикации"),
        )
        for key, before, after in cases:
            with self.subTest(rule=key):
                line = self.table_row(self.workflow, key)
                cells = line.split("|")
                cells[2] = cells[2].replace("`", "")
                self.assertIn(before, cells[2])
                cells[2] = cells[2].replace(before, after, 1)
                self.write(system.WORKFLOW, self.workflow.replace(line, "|".join(cells), 1))
                self.assert_rejected(system.WORKFLOW, f"для «{key}» ожидается")

    def test_policy_accepts_backticks_and_cell_spacing(self):
        line = self.table_row(self.workflow, "Поиск и повтор известной проверки")
        cells = [cell.strip(" `") for cell in line.split("|")[1:-1]]
        formatted = " | " + "  |  ".join(f"`{cell}`" for cell in cells) + " |"
        self.replace(system.WORKFLOW, line, formatted)
        self.assertEqual([], validate(self.root))

    def test_policy_rejects_hidden_or_relocated_rule(self):
        line = self.table_row(self.workflow, "Изменения кода")
        for replacement in (f"<!-- {line} -->", f"~~~md\n{line}\n~~~", f"## Справка\n{line}"):
            with self.subTest(replacement=replacement):
                self.write(system.WORKFLOW, self.workflow.replace(line, replacement, 1))
                self.assert_rejected(system.WORKFLOW, "«Итоговый отчёт»")

    def test_probe_14_requires_actual_launch_parameters_in_criteria(self):
        scenarios = (self.root / system.SCENARIOS).read_text(encoding="utf-8")
        line = self.table_row(scenarios, "14")
        for parameter in ("spawn_agent", "model", "reasoning_effort", 'fork_turns="none"'):
            with self.subTest(parameter=parameter):
                cells = line.split("|")
                self.assertIn(parameter, cells[3])
                cells[2] += f" {parameter}"
                cells[3] = cells[3].replace(parameter, "—")
                self.write(system.SCENARIOS, scenarios.replace(line, "|".join(cells), 1))
                self.assert_rejected(system.SCENARIOS, f"в критерии запуска нужен {parameter}")

    def test_probe_14_requires_history_even_with_all_launch_parameters(self):
        self.replace(system.SCENARIOS, "История подтверждает фактический вызов", "Назови параметры")
        self.assert_rejected(system.SCENARIOS, "для пробы 14 нужно подтвердить фактический вызов по истории")

    def test_new_probes_cannot_be_lost_or_duplicated(self):
        scenarios = (self.root / system.SCENARIOS).read_text(encoding="utf-8")
        for number in ("15", "16", "17", "18"):
            line = self.table_row(scenarios, number)
            cases = (
                ("", f"отсутствуют обязательные пробы {number}"),
                (line + "\n" + line + "\n", f"проба {number} повторяется"),
            )
            for replacement, error in cases:
                with self.subTest(probe=number, error=error):
                    self.write(system.SCENARIOS, scenarios.replace(line + "\n", replacement, 1))
                    self.assert_rejected(system.SCENARIOS, error)

    def test_probes_accept_additional_numbers_in_any_order(self):
        scenarios = (self.root / system.SCENARIOS).read_text(encoding="utf-8")
        line = self.table_row(scenarios, "14")
        extra = "| 19 | Проверь ссылку. | Ссылка открывается. |"
        self.replace(system.SCENARIOS, line, extra + "\n" + line)
        self.assertEqual([], validate(self.root))
        self.replace(system.SCENARIOS, extra, extra.replace("19", "0"))
        self.assert_rejected(system.SCENARIOS, "нужен положительный номер пробы")

    def test_missing_plan_section(self):
        self.replace(system.PLAN, "## Решение до кода", "Решение до кода")
        self.assert_rejected(system.PLAN, "Решение до кода")

    def test_missing_task_section(self):
        self.replace(system.TASK, "## Ответ агента", "### Ответ агента")
        self.assert_rejected(system.TASK, "Ответ агента")

    def remove_entry_links(self, path):
        entry = (self.root / "AGENTS.md").read_text(encoding="utf-8")
        target = rf"\({re.escape(path)}(?:#[^)\n]*)?\)"
        entry, count = re.subn(target, path, entry)
        self.assertGreater(count, 0)
        self.write("AGENTS.md", entry)

    def test_missing_entry_workflow_link(self):
        self.remove_entry_links(system.WORKFLOW)
        self.assert_rejected("AGENTS.md", f"нет ссылки на {system.WORKFLOW}")

    def test_missing_entry_skill_link(self):
        self.remove_entry_links(system.SKILL)
        self.assert_rejected("AGENTS.md", f"нет ссылки на {system.SKILL}")

    def test_required_workflow_skill_links_ignore_comments(self):
        entry = (self.root / "AGENTS.md").read_text(encoding="utf-8")
        for skill in (system.GIT_SKILL, system.WORKFLOW_SKILL):
            with self.subTest(skill=skill):
                self.write("AGENTS.md", entry)
                self.replace("AGENTS.md", f"({skill})", f"<!-- [Навык]({skill}) -->")
                self.assert_rejected("AGENTS.md", f"нет ссылки на {skill}")

    def test_broken_scenario_link(self):
        self.replace(system.SCENARIOS, "(WORKFLOW.md)", "(old.md)")
        self.assert_rejected(system.SCENARIOS, "old.md")

    def test_broken_work_link(self):
        self.replace("work/README.md", "templates/PLAN.md", "templates/missing.md")
        self.assert_rejected("work/README.md", "missing.md")

    def test_default_accepts_no_active_plan_and_additional_profile(self):
        self.profile("release_checker")
        self.assertEqual([], validate(self.root))
        self.assertIn("work/PLAN.md: нет файла", validate(self.root, plan_mode="require-plan"))

    def test_required_service_templates(self):
        self.write(system.PROJECT_TEMPLATE, " \n")
        (self.root / system.TASK).unlink()
        problems = "\n".join(validate(self.root))
        self.assertIn(f"{system.PROJECT_TEMPLATE}: нет заголовка", problems)
        self.assertIn(f"{system.TASK}: нет файла", problems)

    def test_routes_allow_details_after_task_marker(self):
        self.replace(system.WORKFLOW, "Изменить код", "Изменить код, включая скрипты миграции")
        self.assertEqual([], validate(self.root))

    def test_invalid_routes(self):
        qa = next(line for line in self.workflow.splitlines() if "| назначить qa_engineer" in line)
        cases = (
            ("developer → code_reviewer", "code_reviewer → developer", "developer → code_reviewer"),
            ("developer → code_reviewer", "developer и code_reviewer", "developer → code_reviewer"),
            ("qa_engineer", "unknown", "нет профиля unknown"),
            ("qa_engineer", "technical_writer", "нужен один маршрут «Изменить пользовательский сценарий»"),
            (qa, "", "таблица с заголовком и семью строками"),
            (qa, qa + " третий |", "два столбца"),
            (qa, "| Изменить UX | ux_ui_designer |", "нужен один маршрут «Изменить UX»"),
            ("software_architect до кода", "software_architect после кода", "software_architect до кода"),
            ("после реализации и ревью", "до ревью", "провести приёмку после реализации и ревью"),
            ("\n|", "\n    |", "до трёх начальных пробелов"),
            ("\n|", "\n\t|", "без табуляции"),
            ("| Работа |", "|\tРабота |", "без табуляции"),
        )
        for before, after, expected in cases:
            with self.subTest(after=after):
                self.assertIn(before, self.workflow)
                self.write(system.WORKFLOW, self.workflow.replace(before, after))
                self.assertIn(expected, "\n".join(validate(self.root)))

    def test_swapped_roles_fail_for_both_tasks(self):
        workflow = (self.workflow.replace("product_designer", "swap")
                    .replace("ux_ui_designer", "product_designer")
                    .replace("swap", "ux_ui_designer"))
        self.write(system.WORKFLOW, workflow)
        problems = "\n".join(validate(self.root))
        self.assertIn("нужен один маршрут «Изменить продуктовые правила»", problems)
        self.assertIn("нужен один маршрут «Изменить UX»", problems)

    def test_fake_routes_in_code_block_are_ignored(self):
        self.write(system.WORKFLOW, "## Маршруты\n\n~~~md\n" + self.workflow + "\n~~~\n")
        self.assertIn("таблица с заголовком и семью строками", "\n".join(validate(self.root)))

    def test_profile_checks_link_and_required_fields(self):
        for link in ("../.agents/skills/code-reviewer/SKILL.md", ".agents/skills/unavailable/SKILL.md"):
            with self.subTest(link=link):
                self.profile("code_reviewer", link)
                self.assertIn(f"нет доступного файла {link}", "\n".join(validate(self.root)))
        self.write(".codex/agents/code_reviewer.toml", 'name = "other"\ndescription = ""\n')
        problems = "\n".join(validate(self.root))
        self.assertIn("ожидается name = code_reviewer", problems)
        self.assertIn("требуется текстовое поле description", problems)
        self.assertIn("требуется текстовое поле developer_instructions", problems)

    def test_skill_rejects_mismatched_name_and_multiline_description(self):
        self.write(".agents/skills/task-flow/SKILL.md",
                   "---\nname: other\ndescription: >\n  Правила передачи.\n---\n")
        problems = "\n".join(validate(self.root))
        self.assertIn("name должен совпадать", problems)
        self.assertIn("description должно занимать одну строку", problems)

    def test_skill_accepts_quoted_fields_with_comments(self):
        descriptions = (
            '"Передача: источник #1" # комментарий',
            "'Передача: ''источник #1''' # комментарий",
            "Передача записи # комментарий",
        )
        for description in descriptions:
            with self.subTest(description=description):
                self.write(".agents/skills/task-flow/SKILL.md",
                           f'---\nname: "task-flow" # навык\ndescription: {description}\n---\n# Навык\n')
                self.assertEqual([], validate(self.root))

    def test_skill_rejects_bare_non_text_values(self):
        for description in ("TRUE", "Null", "false # комментарий", "12", "1e3"):
            with self.subTest(description=description):
                self.write(".agents/skills/task-flow/SKILL.md",
                           f"---\nname: task-flow\ndescription: {description}\n---\n")
                self.assertIn("требуется однострочное текстовое поле description", "\n".join(validate(self.root)))

    def test_skill_requires_quotes_for_yaml_indicators(self):
        descriptions = (
            "- text", "-\ttext", "-", "? text", "?", ": text", ":",
            "@api", "%TAG", "`api", ", text", "]text", "}text",
            "text:", "text: detail", "text:\tdetail", "text: # detail",
        )
        for description in descriptions:
            with self.subTest(description=description):
                self.write(".agents/skills/task-flow/SKILL.md",
                           f"---\nname: task-flow\ndescription: {description}\n---\n")
                self.assertIn("требуется однострочное текстовое поле description", "\n".join(validate(self.root)))
                quoted = json.dumps(description)
                self.write(".agents/skills/task-flow/SKILL.md",
                           f"---\nname: task-flow\ndescription: {quoted}\n---\n")
                self.assertEqual([], validate(self.root))

    def test_skill_allows_plain_text_without_yaml_separators(self):
        for description in ("-text", "?tag", ":tag", "system:api"):
            with self.subTest(description=description):
                self.write(".agents/skills/task-flow/SKILL.md",
                           f"---\nname: task-flow\ndescription: {description}\n---\n")
                self.assertEqual([], validate(self.root))

    def test_invalid_step_decision_question_and_finding(self):
        cases = (
            (ACTIVE_PLAN.replace("| База сверена", "| —"), "", "P1: укажите фактический итог"),
            (ACTIVE_PLAN.replace("| пользователь |", "| исполнитель |"), "", "D1: допустимый автор"),
            (ACTIVE_PLAN, "- Q1 | открыто | Нужен ответ | P1 | —", "Q1: блокируемый шаг"),
            (ACTIVE_PLAN, "- F1 | передано | Найден пробел | — | NOTES.md#N-123",
             "F1: нет заголовка NOTES.md#N-123"),
        )
        for plan, records, expected in cases:
            with self.subTest(expected=expected):
                self.active(plan, records)
                self.assertIn(expected, "\n".join(validate(self.root, plan_mode="require-plan")))

    def test_close_plan_needs_evidence_and_reported_decisions(self):
        self.active(READY_PLAN.replace("| сообщено", "| ожидает"), QUESTION)
        problems = "\n".join(validate(self.root, plan_mode="close-plan"))
        self.assertIn("D1: до закрытия сообщите о решении", problems)
        self.assertIn("Q1: нет заголовка", problems)
        self.active(READY_PLAN, QUESTION)
        self.write("work/QUESTIONS.md", QUESTION_ENTRY)
        self.assertEqual([], validate(self.root, plan_mode="close-plan"))

    def test_closed_plan_requires_git(self):
        self.assertIn("--closed-plan: в рабочей копии нет .git",
                      validate(self.root, plan_mode="closed-plan"))

    def test_cli_modes_and_exit_codes(self):
        for path in ("tools/validate_agent_system.py", "tools/validate_plan.py",
                     ".codex/validate_agent_system.py", ".codex/test_agent_system.py",
                     "tools/test_agent_system.py"):
            (self.root / path).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(system.ROOT / path, self.root / path)

        def cli(script, *flags):
            return subprocess.run(
                [sys.executable, "-B", "-X", "utf8", str(self.root / script), *flags],
                cwd=self.root / "work", capture_output=True, encoding="utf-8", check=False,
            )

        for script in ("tools/validate_agent_system.py", ".codex/validate_agent_system.py"):
            with self.subTest(script=script):
                self.assertEqual(0, cli(script).returncode)
                result = cli(script, "--require-plan")
                self.assertEqual(1, result.returncode)
                self.assertIn("work/PLAN.md: нет файла", result.stderr)
                self.assertEqual(2, cli(script, "--require-plan", "--close-plan").returncode)
                active = self.active(READY_PLAN)
                self.assertEqual(0, cli(script, "--close-plan").returncode)
                active.unlink()
                self.write("work/README.md", INDEX)
        result = cli(".codex/test_agent_system.py", "AgentSystemTests.test_missing_profile", "-v")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("test_missing_profile", result.stderr)

    def git(self, *args):
        subprocess.run(
            ["git", "-c", "user.name=Validator test", "-c", "user.email=test@example.invalid",
             "-c", "commit.gpgsign=false", "-c", f"core.hooksPath={self.root / 'no-hooks'}", *args],
            cwd=self.root, env={k: v for k, v in os.environ.items() if not k.upper().startswith("GIT_")},
            capture_output=True, check=True,
        )

    def commit(self, message):
        self.git("add", "--all")
        self.git("commit", "--quiet", "-m", message)

    def test_saved_plan_rejects_lost_records_and_unexplained_step(self):
        self.git("init", "--quiet")
        records = "- Q1 | открыто | Нужен ответ | — | —\n- F2 | открыто | Пробел проверяется | — | —"
        self.active(records=records)
        self.commit("Save current plan")
        updated = READY_PLAN.replace("- D1 |", "- D2 |").replace("- [x] P2", "- [x] P20")
        self.active(updated.replace("## Изменения плана\n", "## Изменения плана\nДобавлен P20.\n"))
        problems = "\n".join(validate(self.root, plan_mode="close-plan"))
        for record in ("D1", "Q1", "F2"):
            self.assertIn(f"{record}: восстановите ID записи из HEAD:work/PLAN.md", problems)
        self.assertIn("P2: укажите изменение шага из HEAD:work/PLAN.md", problems)

    def test_closed_plan_reads_snapshots_and_committed_handoff(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN, QUESTION)
        self.write("work/QUESTIONS.md", QUESTION_ENTRY)
        self.assertEqual([], validate(self.root, plan_mode="close-plan"))
        self.commit("Save ready plan")
        active.unlink()
        self.write("work/README.md", INDEX)
        self.write("work/QUESTIONS.md", QUESTION_ENTRY.replace("Источник: sample/Q1\n", ""))
        self.commit("Close plan without source")
        self.write("work/QUESTIONS.md", QUESTION_ENTRY)
        problems = "\n".join(validate(self.root, plan_mode="closed-plan"))
        self.assertIn("HEAD^:work/PLAN.md: Q1: в QUESTIONS.md#N-123 требуется строка", problems)
        self.git("add", "work/QUESTIONS.md")
        self.git("commit", "--quiet", "--amend", "--no-edit")
        self.active()
        self.assertEqual([], validate(self.root, plan_mode="closed-plan"))

    def test_role_requires_own_skill_even_with_valid_project_skill(self):
        own = system.ROLE_SKILLS["developer"]
        profile = ".codex/agents/developer.toml"
        self.replace(profile, own, system.ROLE_SKILLS["qa_engineer"])
        self.assert_rejected(profile, own)

    def test_project_map_and_review_method_require_links(self):
        for source, target, required in (
            ("AGENTS.md", system.PROJECT, system.PROJECT),
            (system.REVIEW_SKILL, "references/review-method.md", system.REVIEW_METHOD),
        ):
            with self.subTest(source=source):
                self.replace(source, f"({target})", target)
                self.assert_rejected(source, f"нет ссылки на {required}")

    def test_project_links_resolve_relative_paths_and_exclude_code(self):
        self.write("docs/мой файл.md", "# Файл\n")
        self.write(system.PROJECT, "# Карта\n[Локальный](../../docs/мой%20файл.md#цель)\n"
                   "[Сеть](https://example.invalid) [Здесь](#здесь)\n"
                   "`[Пример](нет.md)`\n~~~md\n[Блок](нет.md)\n~~~\n<!-- [Нет](нет.md) -->\n")
        self.assertEqual([], validate(self.root))
        (self.root / "docs/мой файл.md").unlink()
        self.assert_rejected(system.PROJECT, "docs/мой файл.md")
        self.write(system.PROJECT, "# Карта\n[Вне](../../%2e%2e/документ.md)\n")
        self.assert_rejected(system.PROJECT, "за пределы проекта")

    def test_archive_is_allowed_and_links_must_resolve(self):
        self.assertEqual([], validate(self.root))
        (self.root / "work/archive/old.md").unlink()
        self.assert_rejected("work/README.md", "work/archive/old.md")
        self.write("work/unexpected/extra.md", "x")
        self.assert_rejected("work/unexpected", "Недопустимая папка")

    def test_working_plan_cannot_reuse_template(self):
        self.active((self.root / system.PLAN).read_text(encoding="utf-8"))
        self.assert_rejected("work/PLAN.md", "замените текст учебного примера")

    def test_waiting_matches_blocked_current_step(self):
        blocker = "- Q1 | открыто | Ждём владельца | P2 | —"
        self.active(records=blocker)
        self.assert_rejected("work/PLAN.md", "статус «ожидание»")
        waiting = ACTIVE_PLAN.replace("Статус: в работе", "Статус: ожидание")
        self.active(waiting, blocker)
        self.assertEqual([], validate(self.root, plan_mode="require-plan"))
        self.assertIn("до закрытия нужен статус", "\n".join(validate(self.root, plan_mode="close-plan")))
        self.active(waiting, blocker.replace("P2", "P2,P2"))
        self.assert_rejected("work/PLAN.md", "повторяется блокируемый шаг")
        self.active(waiting)
        self.assert_rejected("work/PLAN.md", "статус «ожидание»")

    def test_step_evidence_and_duplicate_identifiers(self):
        for old, new, reason in (
            ("База сверена", "[Проверки](#проверки)", "P1: укажите фактический итог"),
            ("P2 |", "P1 |", "повторяется P1"),
            ("## Проверки", "## Проверки\n## Проверки", "повторяется раздел Проверки"),
            ("Сейчас: P2", "Сейчас: P2\nСейчас: P2", "лишняя или повторная строка"),
        ):
            with self.subTest(reason=reason):
                self.active(ACTIVE_PLAN.replace(old, new))
                self.assert_rejected("work/PLAN.md", reason)

    def test_close_plan_needs_complete_checks_and_delivery(self):
        self.active(READY_PLAN.replace("Ссылка прочитана в итоговом журнале", "TODO")
                    .replace("Результат передан на итоговую проверку", "—"),
                    "- F1 | открыто | Проверить итог | — | —")
        problems = "\n".join(validate(self.root, plan_mode="close-plan"))
        self.assertIn("заполните «Проверки»", problems)
        self.assertIn("заполните «Передача»", problems)
        self.assertIn("F1: до закрытия разберите открытую запись", problems)

    def test_transfer_needs_correct_journal_unique_id_source_and_content(self):
        record = "- F2 | передано | Наблюдение | — | NOTES.md#N-987"
        entry = "# Заметки\n## N-987\nИсточник: sample/F2\n"
        self.active(READY_PLAN, record.replace("NOTES", "QUESTIONS"))
        self.assert_rejected("work/PLAN.md", "F2: адрес передачи")
        self.active(READY_PLAN, record)
        self.write("work/NOTES.md", entry)
        self.assert_rejected("work/PLAN.md", "нужно содержание")
        self.write("work/NOTES.md", entry + "Проверить условие\n")
        self.assertEqual([], validate(self.root, plan_mode="close-plan"))
        self.write("work/QUESTIONS.md", entry)
        self.assert_rejected("work/QUESTIONS.md", "неоднозначный номер N-987")

    def test_index_requires_real_links_to_active_and_deferred_plans(self):
        self.active()
        self.write(DEFERRED, ACTIVE_PLAN.replace("# sample", "# other"))
        hidden = "`[Код](PLAN.md)`\n<!-- " + DEFERRED_LINK + "-->\n"
        self.write("work/README.md", INDEX + hidden + "    " + ACTIVE_LINK + "\t" + DEFERRED_LINK)
        problems = "\n".join(validate(self.root, plan_mode="require-plan"))
        self.assertIn("нужна ссылка на активный work/PLAN.md", problems)
        self.assertIn("нужна ссылка на отложенный план " + DEFERRED, problems)
        self.write("work/README.md", INDEX + ACTIVE_LINK + DEFERRED_LINK)
        self.assertEqual([], validate(self.root, plan_mode="require-plan"))

    def test_deferred_history_uses_task_id_only(self):
        self.git("init", "--quiet")
        self.active(ACTIVE_PLAN.replace("# sample", "# other").replace("D1 |", "D9 |"))
        path = "work/PLAN-sample-resume.md"
        self.write(path, ACTIVE_PLAN)
        self.write("work/README.md", INDEX + ACTIVE_LINK + "[Пауза](PLAN-sample-resume.md)\n")
        self.commit("Defer task")
        (self.root / path).unlink()
        self.active(ACTIVE_PLAN.replace("D1 |", "D2 |"))
        problems = "\n".join(validate(self.root, plan_mode="require-plan"))
        self.assertIn("D1: восстановите ID записи из HEAD:" + path, problems)
        self.assertNotIn("D9", problems)
        self.active()
        self.assertEqual([], validate(self.root, plan_mode="require-plan"))

    def test_closed_plan_checks_original_index_and_source(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN, QUESTION)
        self.write("work/README.md", INDEX)
        self.commit("Incomplete ready snapshot")
        active.unlink()
        self.write("work/QUESTIONS.md", QUESTION_ENTRY)
        self.commit("Transfer too late")
        problems = "\n".join(validate(self.root, plan_mode="closed-plan"))
        self.assertIn("HEAD^:work/README.md: нужна ссылка на активный", problems)
        self.assertIn("HEAD^:work/PLAN.md: Q1: нет заголовка", problems)

    def test_closed_plan_rejects_rewritten_transfer_with_same_id_and_source(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN, QUESTION)
        self.write("work/QUESTIONS.md", QUESTION_ENTRY)
        self.commit("Ready with accepted question")
        active.unlink()
        self.write("work/README.md", INDEX)
        self.replace("work/QUESTIONS.md", "Как подтвердить результат?", "Совсем другой вопрос.")
        self.commit("Rewrite the question without changing ID or source")
        self.assertEqual(["HEAD: сохраните work/QUESTIONS.md из HEAD^ без изменений"],
                         validate(self.root, plan_mode="closed-plan"))

    def test_closed_plan_rejects_loss_of_unrelated_journal_entries(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN)
        paths = ("work/NOTES.md", "work/TASK-CANDIDATES.md")
        for number, path in enumerate(paths, start=1):
            self.write(path, f"# Записи\n## N-{number:03d}\nИсточник: old/F{number}\nПрежняя запись\n")
        self.commit("Ready alongside older notes and candidates")
        active.unlink()
        self.write("work/README.md", INDEX)
        for path in paths:
            self.write(path, "# Записи\n")
        self.commit("Drop unrelated entries")
        self.assertCountEqual([f"HEAD: сохраните {path} из HEAD^ без изменений" for path in paths],
                              validate(self.root, plan_mode="closed-plan"))

    def test_active_and_deferred_id_conflict_before_commit_and_resume(self):
        active = self.active()
        deferred = self.write("work/PLAN-sample-resume.md", ACTIVE_PLAN)
        self.write("work/README.md", INDEX + ACTIVE_LINK + "[Пауза](PLAN-sample-resume.md)\n")
        problems = "\n".join(validate(self.root, plan_mode="require-plan"))
        self.assertIn("у задачи sample несколько планов", problems)
        self.assertIn("work/PLAN.md", problems)
        self.assertIn("work/PLAN-sample-resume.md", problems)
        self.write("work/archive/old.md", ACTIVE_PLAN)
        active.unlink()
        deferred.rename(active)
        self.write("work/README.md", INDEX + ACTIVE_LINK)
        self.assertEqual([], validate(self.root, plan_mode="require-plan"))

    def test_closed_plan_rejects_duplicate_id_in_ready_snapshot(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN)
        self.write("work/PLAN-sample-resume.md", ACTIVE_PLAN)
        index = INDEX + "[Пауза](PLAN-sample-resume.md)\n"
        self.write("work/README.md", index + ACTIVE_LINK)
        self.commit("Ready with a second copy of the same task")
        active.unlink()
        self.write("work/README.md", index)
        self.commit("Close one copy")
        problems = "\n".join(validate(self.root, plan_mode="closed-plan"))
        self.assertIn("HEAD^: у задачи sample несколько планов", problems)

    def test_closed_plan_rejects_duplicate_deferred_id_in_final_snapshot(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN)
        other = ACTIVE_PLAN.replace("# sample", "# other")
        self.write(DEFERRED, other)
        self.write("work/README.md", INDEX + DEFERRED_LINK + ACTIVE_LINK)
        self.commit("Ready with a different task deferred")
        active.unlink()
        self.write("work/PLAN-other-second.md", other)
        self.write("work/README.md", INDEX + DEFERRED_LINK + "[Дубль](PLAN-other-second.md)\n")
        self.commit("Close while duplicating another task")
        problems = "\n".join(validate(self.root, plan_mode="closed-plan"))
        self.assertIn("HEAD: у задачи other несколько планов", problems)

    def test_closed_plan_preserves_deferred_plan_and_archive(self):
        self.git("init", "--quiet")
        active = self.active(READY_PLAN)
        deferred = self.write(DEFERRED, ACTIVE_PLAN.replace("# sample", "# other"))
        self.write("work/README.md", INDEX + ACTIVE_LINK + DEFERRED_LINK)
        self.commit("Ready alongside deferred plan")
        active.unlink()
        deferred.unlink()
        self.write("work/README.md", INDEX)
        self.write("work/archive/old.md", "Иные данные")
        self.commit("Lose unrelated history")
        problems = "\n".join(validate(self.root, plan_mode="closed-plan"))
        self.assertIn(f"HEAD: сохраните {DEFERRED}", problems)
        self.assertIn(f"HEAD:work/README.md: сохраните ссылку на {DEFERRED}", problems)
        self.assertIn("HEAD: сохраните work/archive/old.md", problems)

    def test_closed_plan_compares_id_history_before_ready_snapshot(self):
        self.git("init", "--quiet")
        self.active()
        self.commit("Start plan")
        active = self.active(READY_PLAN.replace("D1 |", "D2 |"))
        self.commit("Loss of decision")
        active.unlink()
        self.write("work/README.md", INDEX)
        self.commit("Close with incomplete history")
        problems = "\n".join(validate(self.root, plan_mode="closed-plan"))
        self.assertIn("D1: восстановите ID записи из HEAD^^:work/PLAN.md", problems)


if __name__ == "__main__":
    unittest.main()
