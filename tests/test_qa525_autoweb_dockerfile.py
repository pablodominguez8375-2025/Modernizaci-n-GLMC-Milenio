"""The auto-web producer recipe must not drift from frontend/Dockerfile: same build stage, same runtime config."""
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class AutoWebDockerfile(unittest.TestCase):
    def test_build_stage_and_runtime_match_frontend(self):
        front = (ROOT / "frontend/Dockerfile").read_text()
        ours = (ROOT / "ops/qa525/autoweb/web.Dockerfile").read_text()
        build = front[:front.index("FROM nginx:stable-alpine AS final")].rstrip("\n")
        self.assertIn(build + "\nRUN mkdir -p /out/", ours)
        self.assertTrue(ours.endswith(front[front.index("EXPOSE 80"):]))
        self.assertEqual(ours.count("FROM "), front.count("FROM "))
        final = ours[ours.index("FROM nginx:stable-alpine AS final"):ours.index("EXPOSE 80")]
        layers = [l.split()[0] for l in final.splitlines()[1:] if l and not l.startswith("#")]
        self.assertEqual(layers, ["COPY", "RUN"])  # exactly the 2 content layers above the nginx base

    def test_producer_and_calibration_use_it(self):
        for wf in ("qa-release-envelope.yml", "qa-autoweb-policy-calibrate.yml"):
            self.assertIn("-f ops/qa525/autoweb/web.Dockerfile", (ROOT / ".github/workflows" / wf).read_text())


if __name__ == "__main__":
    unittest.main()
