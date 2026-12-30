"""Проверки на временных копиях только файлов агентской системы."""

import io
import shutil
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

import validate_agent_system as system


class AgentSystemTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        for name in (*system.PROFILES, *system.HEADINGS):
            destination = self.root / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(system.ROOT / name, destination)

    def replace(self, name, old, new):
        path = self.root / name
        text = path.read_text(encoding="utf-8")
        self.assertIn(old, text)
        path.write_text(text.replace(old, new, 1), encoding="utf-8")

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

    def test_missing_plan_section(self):
        self.replace(system.PLAN, "## Решение до кода", "Решение до кода")
        self.assert_rejected(system.PLAN, "Решение до кода")

    def test_missing_task_section(self):
        self.replace(system.TASK, "## Ответ агента", "### Ответ агента")
        self.assert_rejected(system.TASK, "Ответ агента")

    def test_missing_entry_workflow_link(self):
        self.replace("AGENTS.md", f"({system.WORKFLOW})", system.WORKFLOW)
        self.assert_rejected("AGENTS.md", f"нет ссылки на {system.WORKFLOW}")

    def test_missing_entry_skill_link(self):
        self.replace("AGENTS.md", f"({system.SKILL})", system.SKILL)
        self.assert_rejected("AGENTS.md", f"нет ссылки на {system.SKILL}")

    def test_broken_scenario_link(self):
        self.replace(system.SCENARIOS, "(WORKFLOW.md)", "(old.md)")
        self.assert_rejected(system.SCENARIOS, "old.md")

    def test_broken_work_link(self):
        self.replace("work/README.md", "templates/PLAN.md", "templates/missing.md")
        self.assert_rejected("work/README.md", "missing.md")
