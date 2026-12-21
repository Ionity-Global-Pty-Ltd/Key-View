#!/usr/bin/env python3
"""Build Key-View POC + Product Description .docx documents from the official Ionity 2026 Word template.

Usage:
    python tools/build-docx.py [template_path]

Default template lookup order:
    1. argument / env IONITY_TEMPLATE
    2. docs/templates/IONITY_TEMPLATE_2026_OFFICIAL_v1.1.docx  (bundled copy)
    3. G:/My Drive/ionity.digital/.ASSETS-IONITY-2026-/business-pack/06-documents/template-2026-offical-v1-1-1.docx
    4. H:/IONITY/Brand/Assets Repo/ionity-assets/Doc template/Copy of TEMPLATE_2026_OFFICAL_v1.1.docx

Outputs (under docs/docx/):
    Key-View_POC_IONITY-ION-POC-KV-2026-001_v1.0.docx
    Key-View_Product-Description_IONITY-ION-PD-KV-2026-001_v1.0.docx
"""
from __future__ import annotations

import copy
import os
import re
import sys
from pathlib import Path

from docx import Document
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Inches, Pt, RGBColor

ROOT = Path(__file__).resolve().parent.parent
OUT_DIR = ROOT / "docs" / "docx"

TEMPLATE_CANDIDATES = [
    os.environ.get("IONITY_TEMPLATE", ""),
    str(ROOT / "docs" / "templates" / "IONITY_TEMPLATE_2026_OFFICIAL_v1.1.docx"),
    r"G:\My Drive\ionity.digital\.ASSETS-IONITY-2026-\business-pack\06-documents\template-2026-offical-v1-1-1.docx",
    r"H:\IONITY\Brand\Assets Repo\ionity-assets\Doc template\Copy of TEMPLATE_2026_OFFICAL_v1.1.docx",
]

IONITY_BLUE = RGBColor(0x00, 0x66, 0xCC)
IONITY_CYAN = RGBColor(0x00, 0xA6, 0xCC)
DARK = RGBColor(0x14, 0x18, 0x24)


def find_template() -> Path:
    for c in TEMPLATE_CANDIDATES:
        if c and Path(c).is_file():
            return Path(c)
    raise SystemExit("Official Ionity template not found. Pass its path as the first argument.")


def set_para_text(para, text: str) -> None:
    """Replace a paragraph's text while keeping the first run's formatting."""
    runs = para.runs
    if not runs:
        para.add_run(text)
        return
    runs[0].text = text
    for r in runs[1:]:
        r._element.getparent().remove(r._element)


def set_cell_bg(cell, hex_color: str) -> None:
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), hex_color)
    tc_pr.append(shd)


def set_cell_margins(cell, top=60, bottom=60, left=100, right=100) -> None:
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    mar = OxmlElement("w:tcMar")
    for tag, val in (("top", top), ("bottom", bottom), ("start", left), ("end", right)):
        node = OxmlElement(f"w:{tag}")
        node.set(qn("w:w"), str(val))
        node.set(qn("w:type"), "dxa")
        mar.append(node)
    tc_pr.append(mar)


def add_borders_to_table(table, color="C9D3E0") -> None:
    tbl = table._tbl
    tbl_pr = tbl.tblPr
    borders = OxmlElement("w:tblBorders")
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        el = OxmlElement(f"w:{edge}")
        el.set(qn("w:val"), "single")
        el.set(qn("w:sz"), "4")
        el.set(qn("w:space"), "0")
        el.set(qn("w:color"), color)
        borders.append(el)
    tbl_pr.append(borders)


class Builder:
    def __init__(self, template: Path):
        self.doc = Document(str(template))
        self.tpl_table_style = self.doc.tables[0].style if self.doc.tables else None

    # ------------------------------------------------------------ cover
    def set_cover(self, name: str, product_line: str, title: str, focus: str, doc_id_line: str, classification: str) -> None:
        mapping = {
            "[NAME]": name,
            "Ionity System EDGE Computing": product_line,
            "[Title]": title,
            "[Focus area]": focus,
            "CONFIDENTIAL": classification,
        }
        for p in self.doc.paragraphs:
            t = p.text.strip()
            if t in mapping:
                set_para_text(p, mapping[t])
            elif "ION-POC-EDGE-2026-001" in t:
                set_para_text(p, doc_id_line)
        # Header classification
        for sec in self.doc.sections:
            for hp in sec.header.paragraphs:
                for r in hp.runs:
                    if "CONFIDENTIAL" in r.text:
                        r.text = r.text.replace("CONFIDENTIAL", "OPEN SOURCE · MIT")
        self._trim_skeleton()

    def _trim_skeleton(self) -> None:
        """Remove the template skeleton paragraphs after the TOC note, keep cover + TOC table."""
        body = self.doc.element.body
        children = list(body.iterchildren())
        cut_from = None
        for idx, el in enumerate(children):
            if el.tag == qn("w:p"):
                text = "".join(t.text or "" for t in el.iter(qn("w:t")))
                if text.strip().startswith("Note: Page numbers"):
                    cut_from = idx + 1
                    break
        if cut_from is not None:
            for el in children[cut_from:]:
                if el.tag == qn("w:sectPr"):
                    continue
                body.remove(el)

    def fill_toc(self, entries: list[tuple[str, str]]) -> None:
        if not self.doc.tables:
            return
        t = self.doc.tables[0]
        for i, (section, topic) in enumerate(entries):
            row_idx = i + 1
            if row_idx >= len(t.rows):
                break
            cells = t.rows[row_idx].cells
            if len(cells) >= 2:
                set_para_text(cells[0].paragraphs[0], section)
                set_para_text(cells[1].paragraphs[0], topic)
                if len(cells) >= 3:
                    set_para_text(cells[2].paragraphs[0], "—")

    # ------------------------------------------------------------ rich text
    @staticmethod
    def _add_rich(para, text: str) -> None:
        tokens = re.split(r"(\*\*[^*]+\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))", text)
        for tok in tokens:
            if not tok:
                continue
            if tok.startswith("**") and tok.endswith("**"):
                r = para.add_run(tok[2:-2])
                r.bold = True
            elif tok.startswith("`") and tok.endswith("`"):
                r = para.add_run(tok[1:-1])
                r.font.name = "Consolas"
                r.font.size = Pt(9.5)
                r.font.color.rgb = RGBColor(0x00, 0x55, 0x88)
            elif tok.startswith("[") and "](" in tok:
                m = re.match(r"\[([^\]]+)\]\(([^)]+)\)", tok)
                label, url = (m.group(1), m.group(2)) if m else (tok, "")
                r = para.add_run(label)
                r.font.color.rgb = IONITY_BLUE
                r.underline = True
                if url:
                    r2 = para.add_run(f" ({url})")
                    r2.font.size = Pt(9)
                    r2.font.color.rgb = RGBColor(0x60, 0x6A, 0x7A)
            else:
                para.add_run(tok)

    def h1(self, text: str):
        p = self.doc.add_paragraph(style="Heading 1")
        self._add_rich(p, text)
        return p

    def h2(self, text: str):
        p = self.doc.add_paragraph(style="Heading 2")
        self._add_rich(p, text)
        return p

    def h3(self, text: str):
        try:
            p = self.doc.add_paragraph(style="Heading 3")
        except KeyError:
            p = self.doc.add_paragraph()
            r = p.add_run(text)
            r.bold = True
            r.font.color.rgb = IONITY_CYAN
            return p
        self._add_rich(p, text)
        return p

    def p(self, text: str, italic=False, size=None, align=None):
        para = self.doc.add_paragraph()
        self._add_rich(para, text)
        for r in para.runs:
            if italic:
                r.italic = True
            if size:
                r.font.size = Pt(size)
        if align == "center":
            para.alignment = WD_ALIGN_PARAGRAPH.CENTER
        return para

    def lead(self, text: str):
        para = self.p(text, italic=True, size=10.5)
        for r in para.runs:
            r.font.color.rgb = RGBColor(0x3A, 0x41, 0x52)
        return para

    def bullets(self, items: list[str]) -> None:
        for it in items:
            para = self.doc.add_paragraph()
            para.paragraph_format.left_indent = Inches(0.28)
            para.paragraph_format.first_line_indent = Inches(-0.18)
            para.paragraph_format.space_after = Pt(3)
            r = para.add_run("•  ")
            r.font.color.rgb = IONITY_BLUE
            r.bold = True
            self._add_rich(para, it)

    def numbered(self, items: list[str]) -> None:
        for i, it in enumerate(items, 1):
            para = self.doc.add_paragraph()
            para.paragraph_format.left_indent = Inches(0.3)
            para.paragraph_format.first_line_indent = Inches(-0.25)
            para.paragraph_format.space_after = Pt(3)
            r = para.add_run(f"{i}.  ")
            r.bold = True
            r.font.color.rgb = IONITY_BLUE
            self._add_rich(para, it)

    def table(self, headers: list[str], rows: list[list[str]], widths: list[float] | None = None, header_fill="0B1F3A", first_col_bold=False):
        t = self.doc.add_table(rows=1, cols=len(headers))
        try:
            t.style = self.tpl_table_style or "Table Grid"
        except Exception:
            pass
        add_borders_to_table(t)
        hdr = t.rows[0]
        for i, h in enumerate(headers):
            c = hdr.cells[i]
            set_cell_bg(c, header_fill)
            set_cell_margins(c)
            para = c.paragraphs[0]
            para.text = ""
            r = para.add_run(h)
            r.bold = True
            r.font.size = Pt(9.5)
            r.font.color.rgb = RGBColor(0xFF, 0xFF, 0xFF)
        for ri, row in enumerate(rows):
            cells = t.add_row().cells
            for ci, val in enumerate(row):
                c = cells[ci]
                set_cell_margins(c)
                if ri % 2 == 1:
                    set_cell_bg(c, "F3F6FA")
                para = c.paragraphs[0]
                para.text = ""
                self._add_rich(para, str(val))
                for r in para.runs:
                    r.font.size = Pt(9.5)
                    if ci == 0 and first_col_bold:
                        r.bold = True
        if widths:
            for row in t.rows:
                for i, w in enumerate(widths):
                    if i < len(row.cells):
                        row.cells[i].width = Inches(w)
        self.doc.add_paragraph()
        return t

    def callout(self, title: str, text: str, fill="EAF4FF", accent="0066CC") -> None:
        t = self.doc.add_table(rows=1, cols=1)
        add_borders_to_table(t, color=accent)
        c = t.rows[0].cells[0]
        set_cell_bg(c, fill)
        set_cell_margins(c, 120, 120, 160, 160)
        p = c.paragraphs[0]
        p.text = ""
        r = p.add_run(title + "  ")
        r.bold = True
        r.font.color.rgb = IONITY_BLUE
        self._add_rich(p, text)
        self.doc.add_paragraph()

    def footer_note(self, text: str) -> None:
        p = self.p(text, size=8.5, italic=True, align="center")
        for r in p.runs:
            r.font.color.rgb = RGBColor(0x80, 0x8A, 0x9A)

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        self.doc.save(str(path))


# =====================================================================================
#  DOCUMENT 1 — PROOF OF CONCEPT
# =====================================================================================
POC_TOC = [
    ("1", "Executive Summary"),
    ("1.1", "WHY Reasoning — why this POC exists"),
    ("1.2", "Objectives & Success Criteria"),
    ("2", "Proof of Concept — Hypotheses Proven"),
    ("2.1", "What This POC Proves"),
    ("2.2", "Evidence & Smoke-Test Results"),
    ("3", "What Key-View Does"),
    ("3.1", "Capability Overview"),
    ("3.2", "Smart Detection Matrix"),
    ("3.3", "SSH Keys, Certificates & Environment Files"),
    ("3.4", "Localhost Services & Network Availability"),
    ("3.5", "CLI Connectors & Activity Log"),
    ("3.6", "The Floating KEYS Orb — Throw & Bounce"),
    ("4", "Architecture"),
    ("5", "5-Minute Demo Script"),
    ("6", "Security, Privacy & Governance"),
    ("7", "Platforms, Packaging & Installation"),
    ("8", "Known Limits of the POC"),
    ("9", "Next Steps (Post-POC Roadmap)"),
    ("10", "POC Runner & Evidence Files"),
    ("A", "Appendix A — Links & References"),
]


def build_poc(template: Path, out: Path) -> None:
    b = Builder(template)
    b.set_cover(
        name="KEY-VIEW BY IONITY GLOBAL",
        product_line="Key-View 1.2.0 — Signal & Log",
        title="Proof of Concept (POC)",
        focus="Smart credential detection · localhost visibility · activity log — Windows & Linux",
        doc_id_line="ION-POC-KV-2026-001  |  Version 1.0  |  21 December 2026",
        classification="OPEN SOURCE · MIT LICENSED",
    )
    b.fill_toc(POC_TOC)

    b.h1("1. Executive Summary")
    b.lead("Key-View by Ionity Global is a floating KEYS orb for Windows and Linux that shows every active API key, AI key, SSH key, certificate, .env file, localhost service and CLI connector on a machine — 100% locally, without ever displaying a secret value.")
    b.p("This Proof of Concept (POC) validates that one small, open-source desktop utility can answer a question every developer, AI builder, operator and auditor asks daily: **what credentials and services are live on this machine right now?** — safely, privately and in one glance.")
    b.p("The POC is implemented as a shared .NET 10 core library (`KeyView.Core`), a custom-painted WinForms UI for Windows, an Avalonia UI for Linux, a suite of 62 automated tests, real Windows and Linux packages, and a live website at **https://key-view.ionity.co.za** (alias: key-scan.ionity.co.za). Everything is open source under the MIT License with a sealed Open Source Certificate (IONITY-OSS-KV-2026-001).")
    b.callout("POC result:", "PASSED — 17/17 automated POC checks, 62/62 unit tests, Windows and Linux builds verified in CI, both public domains live.", fill="E8F8F1", accent="1E9E6A")

    b.h2("1.1 WHY Reasoning")
    b.p("Credentials accumulate silently: AI provider keys in environment variables with innocent names, forgotten SSH keys, certificates that quietly expire, scattered `.env` files, CLI tools still signed in with old accounts, and local dev servers (Ollama, Vite, PostgreSQL, Redis, SMB…) exposed to the network without anyone noticing.")
    b.p("Existing tools either print secrets in clear text, require cloud accounts and upload data, or cover only one category. Key-View exists to give a **single, honest, local answer** — powered by offline smart detection — while upholding the Ionity Global principle of **private, sovereign, on-device AI and tooling**.")
    b.p("The wider benefit for Ionity Global: a repeatable, auditable open-source reference product that demonstrates Ionity's engineering standards (policy-aligned, privacy-first, tested, documented, officially branded) and feeds directly into the Ionity product portfolio and AEDi ecosystem narrative.")

    b.h2("1.2 Objectives & Success Criteria")
    b.table(
        ["#", "Objective", "Success criterion", "Result"],
        [
            ["O1", "Detect active credentials without exposing values", "Metadata-only JSON; no `value` field; leak-guard tests", "PASS"],
            ["O2", "Smart detection beyond variable names", "Recognises 20+ token shapes by value format", "PASS"],
            ["O3", "Cover all common credential types", "Env keys, SSH keys, certificates, .env files", "PASS"],
            ["O4", "Show localhost services & network state", "Listening TCP table mapped; Loopback vs Exposed; net online/offline", "PASS"],
            ["O5", "Persistent activity log with uptime", "Ledger + JSONL events; status, description, uptime", "PASS"],
            ["O6", "Floating orb UX with throw-and-bounce", "Always-on-top orb, click, drag, velocity flight, edge bounce", "PASS"],
            ["O7", "Windows and Linux deliverables", "Portable zip, Linux tar.gz + .deb, icon pack + .desktop", "PASS"],
            ["O8", "Open source, auditable release", "MIT licence, public repo, certificate, release assets, CI green", "PASS"],
        ],
        widths=[0.35, 1.55, 2.55, 0.6],
    )

    b.h1("2. Proof of Concept — Hypotheses Proven")
    b.h2("2.1 What This POC Proves")
    b.table(
        ["#", "Hypothesis", "Proven by"],
        [
            ["H1", "One desktop utility can show every active credential without exposing secrets.", "KeyView.Core scanners return metadata only (name, scope, length, fingerprint); 62 tests include secret-leak guards on serialized output."],
            ["H2", "Smart detection can recognise secrets by value shape, not just names.", "SmartSecretDetector matches OpenAI / Anthropic / Stripe / GitHub / GitLab / Slack / Discord / AWS / Google / Twilio / Groq / Hugging Face / Replicate / npm / SendGrid / PyPI / DigitalOcean / Shopify / Square / age tokens, JWTs, PEM blocks, webhooks and credentialed connection strings."],
            ["H3", "A floating KEYS orb can stay on top, open a panel and be thrown so it bounces.", "OrbForm (WinForms) and OrbControl (Avalonia): release velocity, edge bounce (restitution 0.74), air drag, position persistence."],
            ["H4", "CLI connectors can be detected fully offline.", "CliScanner checks PATH executables + local session/config evidence for 18 tools; no commands executed, no network."],
            ["H5", "Localhost services can be shown with or without internet access.", "LocalServiceScanner reads the OS listening-socket table (no traffic sent), classifies 30+ ports, flags Loopback vs Exposed; hero shows net online/offline."],
            ["H6", "Every sensed item can be tracked in a persistent activity log.", "ActivityLogService writes activity-state.json + activity-log.jsonl and emits DETECTED / CONNECTED / OPENED / CHANGED / DISCONNECTED / CLOSED / REMOVED / ONLINE / OFFLINE with uptime."],
            ["H7", "One codebase can ship Windows and Linux builds with proper installers.", "Portable zip, Linux tar.gz with install.sh, Debian .deb, hicolor icon pack, .desktop launcher; CI builds and smoke-tests both on windows-latest and ubuntu-latest."],
            ["H8", "The whole product can be open source, auditable and publicly released.", "MIT licence, public repository, sealed Open Source Certificate, GitHub release with checksums."],
        ],
        widths=[0.35, 1.7, 3.0],
    )

    b.h2("2.2 Evidence & Smoke-Test Results")
    b.table(
        ["Check", "Result"],
        [
            ["`dotnet test Key-View.slnx -c Release`", "**62 passed, 0 failed**"],
            ["Windows `KeyView.App.exe --scan`", "exit 0; JSON contains keys, sshKeys, certificates, environmentFiles, services, networkAvailable, activityLog, connectors; **no value field**"],
            ["Windows `KeyView.App.exe --preview <dir>`", "renders 5 PNGs: orb.png, panel-keys.png, panel-detail.png, panel-filter.png, about.png"],
            ["Windows live launch", "alive, responding (~66 MB working set)"],
            ["Linux `keyview --version` / `--scan`", "verified in CI on ubuntu-latest"],
            ["Linux `.deb`", "dpkg-deb --info / --contents verified in CI"],
            ["POC runner `poc/run-poc.ps1`", "**POC PASSED — 17/17 checks**"],
            ["Live site", "https://key-view.ionity.co.za → 200 OK (Cloudflare Worker keyview-edge → GitHub Pages)"],
            ["Live product card", "https://ionity.co.za/software/#keyview → Key-View 1.2.0 Signal & Log"],
            ["Sample scan on build machine", "env keys, SSH keys, certificates, localhost services and CLI connectors detected; no secret values present"],
        ],
        widths=[2.2, 2.85],
    )
    b.p("The POC runner executes the tests, a real metadata-only scan, and the five preview renders, then writes `poc/out/poc-report.json` with counts and PASS/FAIL checks (no personal data). A sanitised sample of the JSON scan output is provided in `poc/sample-output.json`.")

    b.h1("3. What Key-View Does")
    b.h2("3.1 Capability Overview")
    b.table(
        ["Capability", "Detail"],
        [
            ["Floating KEYS orb", "Always-on-top orb showing active item count + AI key count; click → panel; right-click → Open / Rescan / About / Exit; tray icon; remembers position; **throw → bounce**."],
            ["Smart detection", "Environment scopes User / Machine / Session; value-shape detection; 29 known AI provider names; generic noise filter."],
            ["SSH keys", "~/.ssh private & public keys, algorithm, encryption state (header only), OpenSSH SHA256 fingerprint, comment."],
            ["Certificates", "Windows CurrentUser\\My store + local .crt/.cer/.pem/.der/.pfx/.p12 files: subject, issuer, expiry, days left, thumbprint; PFX never unlocked."],
            ["Environment files", ".env, .env.*, *.env — variable names and count only."],
            ["Localhost services", "Listening TCP services with 30+ port descriptions, endpoints, Loopback vs Exposed, HTTP vs TCP; no traffic sent."],
            ["Network status", "net online / net offline in hero; localhost services work with or without network access."],
            ["CLI connectors", "18 tools (GitHub CLI, Git, Firebase, gcloud, Azure, AWS, Docker, npm, OpenCode, Claude Code, Ollama, kubectl, Terraform, Vercel, Netlify, Wrangler, Supabase, Stripe) — offline evidence."],
            ["Dropdown filter", "All types · Environments · AI keys · SSH keys · Certificates · Env files · Localhost services · Cloud · DevOps & tools · Payments · Messaging · Database."],
            ["WHERE cards", "Click any row: location, scope, value length, fingerprint, detector — or key type, issuer, endpoint, variable names."],
            ["Activity log", "Persistent events with kind chips, descriptions and uptime chips (NOW, 3h 12m, 2d 4h)."],
        ],
        widths=[1.5, 3.55],
    )

    b.h2("3.2 Smart Detection Matrix")
    b.table(
        ["Signal", "Examples", "Category"],
        [
            ["OpenAI", "sk-proj-…, sk-svcacct-…, legacy sk-…", "AI"],
            ["Anthropic / Groq / Hugging Face / Replicate", "sk-ant-…, gsk_…, hf_…, r8_…", "AI"],
            ["Stripe / Square / PayPal", "sk_live_, sk_test_, rk_, pk_, sq0atp-, sq0csp-", "Payments"],
            ["GitHub / GitLab / npm / PyPI / Shopify", "ghp_, gho_, ghu_, ghs_, ghr_, github_pat_, glpat-, npm_, pypi-, shpat_", "DevOps"],
            ["Slack / Discord / SendGrid / Twilio", "xoxb-, xoxp-, xapp-, webhook URLs, SG., AC/SK + 32 hex", "Messaging"],
            ["AWS / Google / DigitalOcean", "AKIA…/ASIA… (20 chars), AIza…, dop_v1_…", "Cloud"],
            ["Database / connection strings", "postgres://user:pass@host, DATABASE_URL, *_DSN", "Database"],
            ["Generic", "JWTs (eyJ…), PEM private-key blocks, high-entropy tokens", "Environment"],
        ],
        widths=[1.7, 2.65, 0.8],
    )

    b.h2("3.3 SSH Keys, Certificates & Environment Files")
    b.bullets([
        "**SSH keys:** scans ~/.ssh for id_ed25519, id_rsa, id_ecdsa, id_dsa, *.pem, *.key, PuTTY *.ppk and standalone *.pub keys; reads only the OpenSSH container header to report encryption state; never stores private key material.",
        "**Certificates:** CurrentUser\\My personal store plus .crt/.cer/.pem/.der files in Documents, Desktop, Downloads and common cert folders; de-duplicates store + file copies by thumbprint; PFX/P12 listed without unlocking.",
        "**Environment files:** finds .env / .env.* / *.env in home, Documents, Desktop and Downloads (skips node_modules, .git, bin, obj, virtualenvs and templates); records variable names and count only.",
    ])

    b.h2("3.4 Localhost Services & Network Availability")
    b.p("LocalServiceScanner reads the OS listening-socket table — **no traffic is sent** — and maps known ports: Ollama :11434, Vite :5173, Node/Next :3000, Angular :4200, Flask/ASP.NET :5000/:5001, Live Server :5500, Python/Django/Laravel :8000, proxy/Jenkins :8080, PostgreSQL :5432, MySQL :3306, Redis :6379, MongoDB :27017, Elasticsearch :9200, RabbitMQ :15672, SSH :22, RDP :3389, SMB :445 and system ports.")
    b.bullets([
        "Chips: **LOCALHOST** (loopback only) vs **EXPOSED** (all interfaces/LAN), **HTTP** vs **TCP**.",
        "WHERE card: endpoint URL, listening addresses, scope, service description, network note.",
        "Hero status shows `net online` or `net offline` — localhost services are listed either way.",
    ])

    b.h2("3.5 CLI Connectors & Activity Log")
    b.p("Eighteen CLI connectors are detected offline from executable presence on PATH and each tool's own local config/session evidence (for example GitHub CLI hosts.yml, Firebase configstore JSON, gcloud credentials.db, Claude Code credentials, Docker config, npm auth token, Ollama model folder). Active sessions are sorted first and show status, account (where stored in clear metadata), executable path and evidence path.")
    b.p("The **Activity Log** is a persistent ledger (`activity-state.json`) plus append-only `activity-log.jsonl` under `%LOCALAPPDATA%\\KeyView`. Each event carries kind, action, name, status, description and uptime. Events fire only on change: DETECTED, CONNECTED, RECONNECTED, DISCONNECTED, OPENED, CLOSED, CHANGED, ONLINE, OFFLINE, REMOVED.")

    b.h2("3.6 The Floating KEYS Orb — Throw & Bounce")
    b.bullets([
        "Custom-painted circular orb, 96 logical pixels, obsidian glass with a sapphire-cyan orbital ring, rotating satellites and KEYS / count / AI-count typography.",
        "Drag to move; release with velocity above 140 px/s and the orb flies with your throw, rebounds off the desktop edges with restitution 0.74, slows with air drag and settles where it stops.",
        "Final position is saved to `%LOCALAPPDATA%\\KeyView\\state.json` and restored on next launch.",
        "Click (without drag) opens the panel; right-click opens Open / Rescan now / About / Exit; tray icon mirrors the menu.",
    ])

    b.h1("4. Architecture")
    b.table(
        ["Component", "Responsibility"],
        [
            ["KeyView.Core (net10.0)", "KeyClassifier · SmartSecretDetector · EnvironmentKeyScanner · SshKeyScanner · CertificateScanner · EnvironmentFileScanner · LocalServiceScanner · CliScanner · ActivityLogService · KeyViewScanner"],
            ["KeyView.App (WinForms, net10.0-windows)", "OrbForm · PanelForm · AboutForm · TrayAppContext · PreviewRenderer · Theme"],
            ["KeyView.App.Avalonia (net10.0, Linux)", "OrbWindow/OrbControl · PanelWindow/PanelControl · AboutWindow/AboutControl · DesktopController"],
            ["site/", "Static landing site (key-view.ionity.co.za) → GitHub Pages → Cloudflare Worker keyview-edge"],
            ["packaging/linux + assets/icon-pack", "keyview.desktop · install.sh / uninstall.sh · hicolor 16–1024 px + scalable SVG + symbolic icon"],
            ["poc/", "run-poc.ps1 runner · sample-output.json · README"],
        ],
        widths=[1.9, 3.15],
    )

    b.h1("5. 5-Minute Demo Script")
    b.numbered([
        "Open **https://key-view.ionity.co.za** — show the floating orb hero, features, dropdown-filter preview and downloads.",
        "Run **KeyView.App.exe** from the Windows zip (or launch Key-View on Linux from the menu after installing the .deb).",
        "Orb appears bottom-right with the active count and AI count. Drag slowly → moves. **Flick → it flies and bounces off the desktop edges, then settles.**",
        "Click the orb → panel opens: hero totals, KEYS & CREDENTIALS list with chips, CLI CONNECTORS, ACTIVITY LOG.",
        "Click the dropdown (All types ▾) → switch to SSH keys, Certificates, Env files, Localhost services, AI keys — counts update.",
        "Click any row → WHERE card expands (location, fingerprint, issuer, endpoint — never a secret value). Click a CLI connector → executable, evidence path, status.",
        "Scroll to ACTIVITY LOG → see CONNECTED · GitHub CLI, DETECTED · …, OPENED · localhost:…, NET · ONLINE with descriptions and uptime.",
        "Prove privacy: `KeyView.App.exe --scan | Select-String '\"value\"'` returns no matches.",
    ])

    b.h1("6. Security, Privacy & Governance")
    b.bullets([
        "**100% local scan** — no external network calls, no telemetry, no analytics, no auto-update pings, no accounts.",
        "**Values never shown, stored, logged or transmitted** — only name, scope, length and an 8-character SHA-256 fingerprint.",
        "**No CLI commands executed**; **no traffic sent** to localhost services.",
        "**Certificate metadata only** — private keys never exported; PFX containers never unlocked.",
        "**Only local state** written: `%LOCALAPPDATA%\\KeyView\\` (orb position, activity ledger/log).",
        "**Open source (MIT)** — every line auditable; Open Source Certificate IONITY-OSS-KV-2026-001; runs as standard user (asInvoker).",
        "Aligned with Ionity Global governance principles (Policy 986 AED) and the AEDi privacy-first ecosystem narrative.",
    ])

    b.h1("7. Platforms, Packaging & Installation")
    b.table(
        ["Platform", "Package", "Notes"],
        [
            ["Windows 10 (19041+) / 11 x64", "Key-View-v1.2.0-win-x64.zip", "Portable self-contained single .exe — no installer, no admin, no .NET install needed"],
            ["Linux x64 (Debian/Ubuntu)", "keyview_1.2.0_amd64.deb", "Installs /opt/keyview, /usr/bin/keyview, .desktop entry, hicolor icon pack"],
            ["Linux x64 (any distro)", "Key-View-v1.2.0-linux-x64.tar.gz", "Portable binary + install.sh (--user / --system / --uninstall) + icon pack + .desktop"],
        ],
        widths=[1.55, 1.7, 1.8],
    )

    b.h1("8. Known Limits of the POC")
    b.bullets([
        "Linux build was smoke-tested headlessly in CI (--version, --scan, dpkg-deb); interactive GUI click-through is validated on Windows. A compositor is recommended on Linux for orb transparency.",
        "Certificates cover CurrentUser\\My and common folders (not machine store / smart cards).",
        "High-entropy detection is heuristic: random non-secret env values can appear as 'High-entropy token' (clearly labelled); harness vars such as OPENCODE_* are excluded.",
        "Windows build ships as a portable zip (no MSI/EXE installer) by design; Linux ships .deb + portable tar.gz.",
        "Gemini-generated art was not used (image model required a paid balance); custom vector orb art is used consistently.",
    ])

    b.h1("9. Next Steps (Post-POC Roadmap)")
    b.bullets([
        "Optional Windows installer (MSIX/Inno Setup) and signed builds (SignPath).",
        "Additional certificate stores (LocalMachine\\My, Root) with explicit consent.",
        "Opt-in localhost HTTP title probe behind a setting.",
        "Package-manager distribution (winget / Flathub / AUR).",
    ])

    b.h1("10. POC Runner & Evidence Files")
    b.table(
        ["File", "Purpose"],
        [
            ["poc/run-poc.ps1", "Automated POC: tests → --scan validation → 5 previews → PASS/FAIL report (17 checks)"],
            ["poc/sample-output.json", "Sanitised example of the metadata-only --scan JSON"],
            ["poc/README.md", "How to run the POC, manual checks, demonstration matrix"],
            ["docs/POC.md", "Markdown edition of this document"],
            ["docs/PRODUCT-DESCRIPTION.md", "Full product description document"],
            ["assets/screenshots/", "orb, panel-keys, panel-detail, panel-filter, about renders"],
        ],
        widths=[1.9, 3.15],
    )

    b.h1("Appendix A — Links & References")
    b.table(
        ["Resource", "URL"],
        [
            ["Live site (primary)", "https://key-view.ionity.co.za"],
            ["Live site (alias)", "https://key-scan.ionity.co.za"],
            ["Product page", "https://ionity.co.za/software/#keyview"],
            ["GitHub repository (MIT)", "https://github.com/Ionity-Global-Pty-Ltd/Key-View"],
            ["Release v1.2.0", "https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/tag/v1.2.0"],
            ["Open Source Certificate", "IONITY-OSS-KV-2026-001 — OPEN-SOURCE-CERTIFICATE.md"],
            ["Issuer", "Ionity Global (Pty) Ltd · www.ionity.today · ai@ionity.today"],
        ],
        widths=[1.6, 3.45],
    )
    b.footer_note("Key-View POC · ION-POC-KV-2026-001 · v1.0 · 21 December 2026 · Open Source (MIT) · © 2018–2026 Antwerp Designs | Ionity Global (Pty) Ltd")
    b.save(out)


# =====================================================================================
#  DOCUMENT 2 — PRODUCT DESCRIPTION
# =====================================================================================
PD_TOC = [
    ("1", "Executive Summary"),
    ("1.1", "Positioning & Value Proposition"),
    ("1.2", "Product at a Glance"),
    ("2", "The Problem"),
    ("3", "Product Overview — Key Features"),
    ("3.1", "Floating KEYS Orb & Throw-and-Bounce"),
    ("3.2", "Smart Credential Detection"),
    ("3.3", "Environments, SSH Keys, Certificates & .env Files"),
    ("3.4", "Localhost Services & Network Availability"),
    ("3.5", "CLI Connectors (18, Offline)"),
    ("3.6", "Dropdown Filter & WHERE Cards"),
    ("3.7", "Persistent Activity Log"),
    ("3.8", "Design & Icon Pack"),
    ("4", "Privacy & Security"),
    ("5", "Target Audience"),
    ("6", "Platforms, Installers & Requirements"),
    ("7", "Technical Specifications"),
    ("8", "Differentiators"),
    ("9", "Pricing & Licensing"),
    ("10", "Release History, Links & Marks"),
]


def build_pd(template: Path, out: Path) -> None:
    b = Builder(template)
    b.set_cover(
        name="KEY-VIEW BY IONITY GLOBAL",
        product_line="Key-View 1.2.0 — Signal & Log",
        title="Product Description",
        focus="Your keys, at a glance — floating KEYS orb for Windows & Linux",
        doc_id_line="ION-PD-KV-2026-001  |  Version 1.0  |  21 December 2026",
        classification="OPEN SOURCE · MIT LICENSED",
    )
    b.fill_toc(PD_TOC)

    b.h1("1. Executive Summary")
    b.lead("Key-View by Ionity Global is a free, open-source desktop utility that puts a floating KEYS orb on top of your windows and shows — at a glance — every active API key, AI key, SSH key, certificate, .env file, localhost service and CLI connector on your machine.")
    b.p("Click the orb for a clean panel packed with **smart detection**, a **category dropdown**, **WHERE-details** for every item, and a **persistent activity log** with status, description and uptime. Grab the orb and **throw it — it bounces** around the desktop. Everything runs **100% locally**: values are never displayed, stored, logged or transmitted.")
    b.h2("1.1 Positioning & Value Proposition")
    b.p("**Your keys, at a glance** — the floating KEYS orb that senses every key, certificate, localhost service and CLI connector on your PC: open source, private and 100% local.")
    b.p("Key-View answers the daily question — *what credentials and services are live on this machine right now?* — in one glance, without showing a single secret. It fits developers, AI builders, DevOps engineers, security teams and auditors, and showcases Ionity Global's privacy-first, on-device engineering standard.")
    b.h2("1.2 Product at a Glance")
    b.table(
        ["Attribute", "Detail"],
        [
            ["Product name", "Key-View by Ionity Global"],
            ["Version", "1.2.0 — Signal & Log"],
            ["Company / Author", "Ionity Global (Pty) Ltd · Johan Wilhelm van Antwerp"],
            ["Licence", "MIT (open source) · Open Source Certificate IONITY-OSS-KV-2026-001"],
            ["Platforms", "Windows 10/11 x64 · Linux x64"],
            ["Technologies", ".NET 10 · WinForms (Windows) · Avalonia 11 (Linux) · xUnit"],
            ["Websites", "https://key-view.ionity.co.za (alias: https://key-scan.ionity.co.za)"],
            ["Repository", "https://github.com/Ionity-Global-Pty-Ltd/Key-View"],
            ["Price", "Free (MIT open source)"],
            ["Privacy posture", "100% local, no telemetry, no accounts, no external requests"],
        ],
        widths=[1.5, 3.55],
    )

    b.h1("2. The Problem")
    b.p("Developers, AI builders, ops engineers and security-conscious power users accumulate credentials everywhere:")
    b.bullets([
        "API and AI provider keys hidden in User / Machine / Session environment variables — sometimes under misleading names.",
        "SSH key pairs, encrypted or not, with public fingerprints nobody checks.",
        "Certificates (store and file-based) that silently expire.",
        "Scattered `.env` files in project folders.",
        "CLI tools logged in with stale or unexpected accounts (GitHub, Google Cloud, Azure, AWS, Firebase, Vercel, Netlify, Wrangler, Supabase, Stripe, Docker, npm, kubectl, Terraform, Claude Code, OpenCode, Ollama).",
        "Local dev servers and databases (Ollama, Vite, Node, PostgreSQL, Redis, SMB…) exposed to the network by accident.",
    ])
    b.p("Existing tools either dump secrets in plain text, require cloud accounts, or cover only one category. Key-View provides **one private, local answer** across all of them.")

    b.h1("3. Product Overview — Key Features")
    b.h2("3.1 Floating KEYS Orb & Throw-and-Bounce")
    b.bullets([
        "Always-on-top, draggable, custom-painted obsidian-glass orb with sapphire-cyan orbit ring, rotating satellites and live counts (active items + AI keys).",
        "**Throw & bounce physics** — release with flick velocity and the orb flies, bounces off desktop edges (restitution 0.74) with air drag, spins slightly on settling and remembers its final position.",
        "Click → panel; right-click → Open · Rescan now · About · Exit; tray icon with the same menu; single-instance guard.",
    ])

    b.h2("3.2 Smart Credential Detection")
    b.table(
        ["Signal", "Recognised shapes", "Category"],
        [
            ["AI providers", "sk-proj-, sk-svcacct-, sk-ant-, legacy sk-, gsk_, hf_, r8_; 29 known provider variable names (OpenAI, Azure OpenAI, Anthropic, Gemini, DeepSeek, OpenRouter, Groq, Mistral, Cohere, Perplexity, xAI, Together, Fireworks, Replicate, Hugging Face, Voyage AI, Cerebras, DeepInfra, SambaNova, AI21, Jina, LangSmith, Pinecone…)", "AI"],
            ["Payments", "sk_live_, sk_test_, rk_live_, rk_test_, pk_live_, pk_test_, sq0atp-, sq0csp-", "Payments"],
            ["DevOps / code", "ghp_, gho_, ghu_, ghs_, ghr_, github_pat_, glpat-, npm_, pypi-, shpat_, shpss-", "DevOps"],
            ["Messaging", "xoxb-, xoxp-, xoxa-, xapp-, Slack & Discord webhook URLs, SG., Twilio AC/SK SIDs", "Messaging"],
            ["Cloud", "AKIA…/ASIA… (20 chars), AIza…, dop_v1_…", "Cloud"],
            ["Database", "Credentialed connection strings postgres://user:pass@host, DATABASE_URL, *_DSN, *_CONNECTION_STRING", "Database"],
            ["Environment", "JWTs (eyJ…), PEM private-key blocks, generic high-entropy tokens (24+ chars, letters + digits, entropy ≥ 3.6)", "Environment"],
        ],
        widths=[1.15, 3.1, 0.8],
    )
    b.p("Noise filter: harness/session variables such as OPENCODE_*, PWD, GH_PAGER, SSH_AUTH_SOCK and GPG_AGENT_INFO are ignored. Environment scopes: User (HKCU\\Environment) → Machine → Session-only precedence.")

    b.h2("3.3 Environments, SSH Keys, Certificates & .env Files")
    b.bullets([
        "**Environments:** active env-var credentials across User, Machine and Session scopes, each with scope, source, category, value length, 8-character SHA-256 fingerprint and detected provider/detector.",
        "**SSH keys:** ~/.ssh private keys (id_ed25519, id_rsa, id_ecdsa, id_dsa, *.pem, *.key, PuTTY *.ppk) and standalone .pub keys — algorithm, private/public, encryption state (header only), OpenSSH SHA256 fingerprint, comment, path. Private key material never stored or shown.",
        "**Certificates:** Windows CurrentUser\\My personal store + local .crt/.cer/.pem/.der/.pfx/.p12 files: subject, issuer, valid-from/to, days remaining, expired flag, thumbprint, private-key flag; duplicates de-duplicated; PFX/P12 listed without unlocking.",
        "**Environment files:** .env, .env.* and *.env in common project locations — variable names and count only (skips node_modules, .git, bin, obj, virtualenvs, templates).",
    ])

    b.h2("3.4 Localhost Services & Network Availability")
    b.p("Lists listening TCP sockets from the OS table (**no traffic is sent**) with readable descriptions for 30+ ports: Ollama :11434, Vite :5173, Node/Next :3000, Angular :4200, Astro :4321, Tauri :1420, Flask/ASP.NET :5000/:5001, Live Server :5500, Python/Django/Laravel :8000, proxy/Jenkins :8080, PostgreSQL :5432, MySQL :3306, Redis :6379, MongoDB :27017, Elasticsearch :9200, RabbitMQ :15672, SSH :22, RDP :3389, SMB :445 and system ports.")
    b.bullets([
        "Chips: LOCALHOST (loopback only) vs EXPOSED (all interfaces/LAN); HTTP vs TCP.",
        "WHERE card: endpoint URL, listening addresses, scope, service description and network note.",
        "Hero status: net online / net offline — localhost services work **with or without** internet access.",
    ])

    b.h2("3.5 CLI Connectors (18, Offline)")
    b.p("GitHub CLI, Git, Firebase CLI, Google Cloud SDK (gcloud), Azure CLI, AWS CLI, Docker, npm, OpenCode, Claude Code, Ollama, kubectl, Terraform, Vercel, Netlify, Wrangler (Cloudflare), Supabase, Stripe CLI. Detection is evidence-based: executable on PATH plus each tool's own local config/session file — never by executing the tool, never over the network. Active sessions are sorted first; each row shows status, account (where stored in clear profile metadata), executable path and evidence path.")

    b.h2("3.6 Dropdown Filter & WHERE Cards")
    b.bullets([
        "**Dropdown filter:** All types · Environments · AI keys · SSH keys · Certificates · Env files · Localhost services · Cloud · DevOps & tools · Payments · Messaging · Database — live count badges, resets selection on change.",
        "**WHERE cards:** click any row to expand location details — registry hive/scope/length/fingerprint/detector; key type/encryption/fingerprint/comment; issuer/validity/thumbprint; variable names; or endpoint/bind/scope/service/network note.",
    ])

    b.h2("3.7 Persistent Activity Log")
    b.bullets([
        "Local ledger `activity-state.json` + append-only `activity-log.jsonl` in `%LOCALAPPDATA%\\KeyView` (Linux: `~/.local/share/KeyView`).",
        "Tracks every sensed item (env key, SSH key, certificate, .env file, CLI connector, localhost service, network state) with first-seen uptime, status and connection description.",
        "Events only on real change: DETECTED · CONNECTED · RECONNECTED · DISCONNECTED · OPENED · CLOSED · CHANGED · ONLINE · OFFLINE · REMOVED.",
        "Panel section ACTIVITY LOG shows the latest events with kind chips (ENV · AI · SSH · CERT · ENV FILE · LOCAL · CLI · NET) and uptime chips (NOW, 3h 12m, 2d 4h).",
    ])

    b.h2("3.8 Design & Icon Pack")
    b.bullets([
        "Ionity obsidian-glass visual language (#3366FF → #00D2FF gradient accents), custom-drawn flicker-free panel, per-monitor DPI aware.",
        "Bespoke orb icon pack: SVG master, PNG 16–1024 px, multi-resolution .ico; Linux hicolor theme with scalable SVG + symbolic monochrome icon; freedesktop .desktop launcher.",
        "Official Ionity node mark from index.ionity.co.za; minimal landing site with antigravity particle hero, Roboto typography and preview gallery at https://key-view.ionity.co.za.",
    ])

    b.h1("4. Privacy & Security")
    b.bullets([
        "**100% local scan** — no external network calls, no telemetry, no analytics, no auto-update pings, no accounts.",
        "**Values are never shown, stored, logged or transmitted** — only name, scope, length and an 8-character SHA-256 fingerprint.",
        "**No CLI commands are executed** to detect connectors; **no traffic is sent** to localhost services.",
        "**Certificate metadata only** — private keys never exported; PFX containers never unlocked.",
        "**One small state area** written by the app: `%LOCALAPPDATA%\\KeyView\\` (orb position, activity ledger/log).",
        "**Open source (MIT)** — every line auditable, reproducible smoke tests, Open Source Certificate sealed in the repo and About card.",
        "Runs as a standard user (`asInvoker`, no UAC prompt).",
    ])

    b.h1("5. Target Audience")
    b.table(
        ["Audience", "Value"],
        [
            ["Developers", "See which API keys are live in the environment before a build leaks one; know the exact registry hive each lives in."],
            ["AI builders", "One orb for OpenAI, Anthropic, Gemini, DeepSeek, Groq and every other provider key, with AI count always visible."],
            ["Ops & DevOps", "Check at a glance which cloud CLIs are signed in and which local services are listening or exposed."],
            ["Security-minded teams", "Verify a workstation without exposing a secret: offline evidence, masked values, fingerprints instead of keys."],
            ["Reviewers & auditors", "Public MIT source, sealed certificate, reproducible smoke tests and POC runner."],
        ],
        widths=[1.5, 3.55],
    )

    b.h1("6. Platforms, Installers & Requirements")
    b.table(
        ["Platform", "Package", "Notes"],
        [
            ["Windows 10 (build 19041+) / 11 x64", "Key-View-v1.2.0-win-x64.zip", "Portable, self-contained single .exe — no installer, no admin rights, no .NET installation needed"],
            ["Linux x64 — Debian/Ubuntu", "keyview_1.2.0_amd64.deb", "Installs /opt/keyview, /usr/bin/keyview, /usr/share/applications/keyview.desktop, hicolor icons. Depends: libx11-6, libice6, libsm6, libfontconfig1, libicu…"],
            ["Linux x64 — any distro", "Key-View-v1.2.0-linux-x64.tar.gz", "Self-contained binary + install.sh (--user / --system / --uninstall) + icon pack + .desktop launcher"],
        ],
        widths=[1.55, 1.75, 1.75],
    )

    b.h1("7. Technical Specifications")
    b.table(
        ["Item", "Value"],
        [
            ["Runtime", ".NET 10 (self-contained — nothing to install)"],
            ["Windows UI", "WinForms custom-painted (OrbForm, PanelForm, AboutForm)"],
            ["Linux UI", "Avalonia 11.3 (OrbWindow, PanelWindow, AboutWindow)"],
            ["Core library", "KeyView.Core (net10.0) shared by both UIs and tests"],
            ["Tests", "62 xUnit tests — smart shape detection, env scopes, SSH, certificates, .env files, localhost classification, activity-log lifecycle/uptime, secret-leak guards"],
            ["CLI switches", "--version · --scan (metadata-only JSON) · --preview <dir> (5 PNG renders)"],
            ["Scan time", "~0.3–2.5 s depending on folder depth (background, every 30 s)"],
            ["State location", "%LOCALAPPDATA%\\KeyView on Windows · ~/.local/share/KeyView on Linux"],
            ["Licence", "MIT"],
            ["Version", "1.2.0 — Signal & Log"],
        ],
        widths=[1.4, 3.65],
    )

    b.h1("8. Differentiators")
    b.table(
        ["Differentiator", "Key-View", "Typical alternatives"],
        [
            ["Shows secret values", "Never — metadata + fingerprint only", "Often print or reveal values"],
            ["Coverage", "Env keys, AI keys, SSH, certificates, .env, localhost services, CLI connectors", "Single category"],
            ["Cloud dependency", "None — 100% local, offline", "Accounts, uploads or telemetry"],
            ["Detection", "Smart value-shape + name rules + noise filter", "Name-only regex"],
            ["Activity history", "Persistent log with status, description, uptime", "Rarely"],
            ["UX", "Floating throwable orb + clean panel + dropdown + WHERE cards", "CLI dumps or plain lists"],
            ["Licence", "MIT open source, Open Source Certificate", "Proprietary / closed"],
            ["Cost", "Free", "Subscriptions or paid tiers"],
        ],
        widths=[1.25, 2.05, 1.75],
    )

    b.h1("9. Pricing & Licensing")
    b.bullets([
        "**Price:** Free — no ads, no accounts, no paid tiers.",
        "**Licence:** MIT License (use, copy, modify, merge, publish, distribute, sublicense, sell — preserve copyright and permission notice).",
        "**Open Source Certificate:** IONITY-OSS-KV-2026-001 (markdown + sealed SVG edition) included in repo and About card.",
        "**Marks:** Key-View, Ionity Global, Ionity and AEDi names/logos are marks of Ionity Global (Pty) Ltd; official Ionity brand assets remain Ionity property.",
    ])

    b.h1("10. Release History, Links & Marks")
    b.table(
        ["Version", "Codename", "Highlights"],
        [
            ["1.2.0", "Signal & Log", "Persistent activity log (status/description/uptime), localhost services + network availability, cache-busted site, new product banner"],
            ["1.1.0", "Smart Detection", "Value-shape detection, SSH keys, certificates, .env files, dropdown filter, throw-and-bounce orb, Linux Avalonia app + .deb/tar.gz, hicolor icon pack + .desktop"],
            ["1.0.0", "First Smoke Test", "Floating KEYS orb, active env key scanner, 18 CLI connectors, MIT + Open Source Certificate, static site"],
        ],
        widths=[0.6, 1.25, 3.2],
    )
    b.table(
        ["Resource", "URL"],
        [
            ["Live site", "https://key-view.ionity.co.za (alias https://key-scan.ionity.co.za)"],
            ["Product page", "https://ionity.co.za/software/#keyview"],
            ["Repository", "https://github.com/Ionity-Global-Pty-Ltd/Key-View"],
            ["Release v1.2.0", "https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/tag/v1.2.0"],
            ["Windows download", "Key-View-v1.2.0-win-x64.zip"],
            ["Linux downloads", "keyview_1.2.0_amd64.deb · Key-View-v1.2.0-linux-x64.tar.gz"],
            ["Company", "Ionity Global (Pty) Ltd · www.ionity.today · ai@ionity.today"],
        ],
        widths=[1.4, 3.65],
    )
    b.footer_note("Key-View Product Description · ION-PD-KV-2026-001 · v1.0 · 21 December 2026 · Open Source (MIT) · © 2018–2026 Antwerp Designs | Ionity Global (Pty) Ltd")
    b.save(out)


def main() -> None:
    template = Path(sys.argv[1]) if len(sys.argv) > 1 else find_template()
    print(f"Template: {template}")
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    poc_out = OUT_DIR / "Key-View_POC_IONITY-ION-POC-KV-2026-001_v1.0.docx"
    pd_out = OUT_DIR / "Key-View_Product-Description_IONITY-ION-PD-KV-2026-001_v1.0.docx"
    build_poc(template, poc_out)
    print(f"Wrote {poc_out} ({poc_out.stat().st_size // 1024} KB)")
    build_pd(template, pd_out)
    print(f"Wrote {pd_out} ({pd_out.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    main()
