import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
DOCUMENT = ROOT / "docs" / "mvp-scope-and-business-rules.md"


class MvpScopeDocumentTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.content = DOCUMENT.read_text(encoding="utf-8")

    def test_document_contains_required_sections(self):
        required_sections = (
            "## Roles and authorization",
            "## User workflows",
            "## Product and category rules",
            "## Cart behavior",
            "## Order and payment states",
            "## Cancellation and refund rules",
            "## Inventory policy",
            "## Non-goals",
        )
        for section in required_sections:
            with self.subTest(section=section):
                self.assertIn(section, self.content)

    def test_document_contains_order_and_payment_state_machines(self):
        self.assertIn("Allowed transitions:", self.content)
        self.assertIn("PendingPayment -> Paid", self.content)
        self.assertIn("Pending -> Succeeded", self.content)

    def test_readme_links_scope_document(self):
        readme = (ROOT / "README.md").read_text(encoding="utf-8")
        self.assertIn(
            "[MVP scope and business rules](docs/mvp-scope-and-business-rules.md)",
            readme,
        )


if __name__ == "__main__":
    unittest.main()
