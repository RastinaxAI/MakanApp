"""اجرای آفلاین داده‌های مصنوعی؛ هیچ مسیر شبکه‌ای یا اعتبار زنده‌ای وجود ندارد."""
import csv
import hashlib
import json
from collections import Counter
from datetime import datetime
from pathlib import Path

from jsonschema import Draft202012Validator, FormatChecker
from openapi_spec_validator import validate

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent


def require(condition, label):
    if not condition:
        raise ValueError(label)


def unique(pairs):
    require(len(pairs) == len(dict(pairs)), "duplicate key")
    return dict(pairs)


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)


def validator(path):
    schema = load(path)
    Draft202012Validator.check_schema(schema)
    return Draft202012Validator(schema, format_checker=FormatChecker())


REQUEST = validator(ROOT / "AI_SCOPED_REQUEST_SCHEMA.json")
RESPONSE = validator(ROOT / "AI_SCOPED_RESPONSE_SCHEMA.json")
ERROR = validator(ROOT / "AI_SCOPED_ERROR_SCHEMA.json")
CONTAINER = validator(HERE / "fixture.schema.json")
INDEX = validator(HERE / "index.schema.json")


def instant(text):
    return datetime.fromisoformat(text.replace("Z", "+00:00"))


def digest(text):
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def pin(source, version):
    return source + ":" + str(version)


def allowed(state, auth, session_ref, now):
    p = auth["principal"]
    if (p != state["principal"] or session_ref != state["session_ref"] or
            now >= instant(state["session_end"]) or not all(state[k] for k in (
                "role_active", "membership_active", "session_active", "publication_active", "safety_approved"))):
        return False
    if state["relationships"] != auth["relations"] or state["allowed"] != auth["allowed_publications"]:
        return False
    actual = [{"source_id": r["source_id"], "published_version": r["published_version"]} for r in auth["publications"]]
    if actual != state["allowed"] or p["organization_id"] != state["assignment_org"]:
        return False
    if p["effective_role"] == "Parent" and p["selected_child_id"] not in state["current_children"]:
        return False
    if auth["kind"] == "ClassShared":
        return p["selected_class_id"] is not None
    if auth["kind"] == "TeacherPrivate":
        if p["effective_role"] != "Teacher" or p["membership_id"] != p["teacher_id"]:
            return False
    elif p["effective_role"] != "Student" or p["student_id"] != p["organization_person_id"]:
        return False
    return all(r["owner_user_id"] == p["actor_user_id"] for r in auth["publications"])


def indexed(case, auth):
    # دادهٔ مصنوعی هر بردار یک منبع با چند نسخه و متن UTF-8 دارد.
    index = case["index"]
    if not INDEX.is_valid(index):
        return "INVALID_CONTRACT"
    if len(index["publications"]) > 1:
        return "UNSUPPORTED"
    source, = auth["publications"]
    actor = auth["principal"]
    source_id, number = source["source_id"], source["published_version"]
    asset, = index["assets"]
    publication, = index["publications"]
    expected = pin(source_id, number)
    if auth["kind"] != "ClassShared":
        if (actor["teacher_id"] != publication["owner_teacher_id"] or
                actor["student_id"] != publication["owner_student_id"] or
                actor["actor_user_id"] != asset["owner_user_id"]):
            return "DENY"
    unavailable = "SOURCE_UNAVAILABLE"
    if (asset["source_asset_id"] != source_id or asset["status"] != "ACTIVE" or
            asset["owner_user_id"] != source["created_by_user_id"] or
            asset["sha256"] != source["versions"][0]["sha256"] or
            asset["organization_id"] != actor["organization_id"] or
            publication["publication_id"] != expected or publication["source_asset_id"] != source_id or
            publication["source_version_id"] != expected or publication["publication_status"] != "ACTIVE" or
            publication["ingestion_status"] != "ACTIVE" or publication["title"] != source["title"] or
            publication["published_at_utc"] != source["published_at_utc"] or
            publication["class_id"] != actor["selected_class_id"] or publication["organization_id"] != actor["organization_id"]):
        return unavailable
    if not (number == len(source["versions"]) == len(index["versions"]) == len(case["file_ledger"])):
        return unavailable
    for i, (file, version, raw) in enumerate(zip(source["versions"], index["versions"], case["file_ledger"]), 1):
        if not (file["number"] == version["version_number"] == raw["number"] == i and
                version["source_asset_id"] == raw["sourceId"] == source_id and file["file_id"] == raw["fileAssetId"] and
                version["source_version_id"] == pin(source_id, i) and
                version["supersedes_version_id"] == (pin(source_id, i-1) if i > 1 else None) and
                file["sha256"] == version["sha256"] == raw["sha256"] == digest(raw["utf8Text"]) and
                file["size_bytes"] == len(raw["utf8Text"].encode()) and
                version["created_at_utc"] == file["created_at_utc"] and
                version["extraction_status"] == "EXTRACTED" and version["indexing_status"] == "ACTIVE"):
            return unavailable
    pg = case["paging"]
    if (not pg["complete"] or pg["more"] or len(pg["page_data"].encode()) > pg["limit"] or
            len(pg["received"]) != pg["expected"] or any(i != v for i, v in enumerate(pg["received"], 1))):
        return unavailable
    if not index["chunks"]:
        return "SOURCE_MISSING"
    seen = set()
    for chunk in index["chunks"]:
        citation = chunk["citation"]
        if (chunk["chunk_id"] in seen or chunk["index_status"] != "ACTIVE" or
                chunk["version_number"] != number or citation["version_number"] != number or
                citation["uploaded_by_role"] != source["versions"][-1]["uploaded_by_role"] or
                citation["title"] != publication["title"] or citation["source_type"] != publication["visibility"] or
                chunk["content"] != case["file_ledger"][-1]["utf8Text"] or
                any(chunk[k] != publication[k] for k in ("organization_id", "school_id", "class_id", "visibility",
                                                        "owner_teacher_id", "owner_student_id")) or
                any(chunk[k] != publication[k] or citation[k] != publication[k]
                    for k in ("source_asset_id", "publication_id", "source_version_id")) or
                any(chunk[k] != citation[k] for k in ("section_title", "page_start", "page_end"))):
            return unavailable
        seen.add(chunk["chunk_id"])
    return None


def simulate(case):
    # این تابع به شناسهٔ سناریو و expected رجوع نمی‌کند.
    body = case["prepare"]
    auth, binding = body["authority"], body["binding"]
    actor = auth["principal"]
    now = instant(case["clock"])
    fault = case["dependency_fault"]
    calls = prior = 0
    visual = False

    def result(decision, code):
        chat, stream = "reject_before_delivery", "problem_before_start"
        if decision == "ALLOW":
            chat, stream = "answer_with_citation", "start_delta_done"
        elif decision == "INTERRUPTED":
            stream = "start_delta_error_no_done"
        elif decision == "UNSUPPORTED":
            chat = stream = "unsupported"
        elif decision == "DISABLED":
            chat = stream = "no_scoped_call"
        return dict(decision=decision, error=code, provider_calls=calls, prior_request_provider_calls=prior,
                    chat=chat, stream=stream, requires_visual_context=visual,
                    result="AI_REVIEW_REQUIRED" if decision == "UNSUPPORTED" else "OFFLINE_VECTOR")

    if not case["enabled"]:
        return result("DISABLED", "AI_FEATURE_DISABLED")
    fields = dict(userId="actor_user_id", role="effective_role", organizationId="organization_id",
                  classId="selected_class_id", childId="selected_child_id")
    for key, value in case["selectors"].items():
        if key not in fields or actor[fields[key]] != value:
            return result("DENY", "AI_SOURCE_NOT_ALLOWED")
    if fault == "deny" or not allowed(case["trusted"], auth, case["session_ref"], now):
        return result("DENY", "AI_SOURCE_NOT_ALLOWED")
    issued, expires = instant(auth["issued_at_utc"]), instant(auth["expires_at_utc"])
    if not REQUEST.is_valid(body):
        return result("INVALID_CONTRACT", "AI_SOURCE_REQUEST_INVALID")
    if now < issued or now >= expires or (now-issued).total_seconds() > 300:
        return result("EXPIRED", "AI_SOURCE_CONTEXT_MISMATCH")
    if expires > instant(case["trusted"]["session_end"]) or not 0 < (expires-issued).total_seconds() <= 300:
        return result("INVALID_CONTRACT", "AI_SOURCE_REQUEST_INVALID")
    if fault == "missing":
        return result("SOURCE_MISSING", "AI_SOURCE_NOT_FOUND")
    if fault == "timeout":
        return result("TIMEOUT", "AI_SERVICE_TIMEOUT")
    if fault == "unavailable":
        return result("UNAVAILABLE", "AI_SERVICE_UNAVAILABLE")
    invalid = indexed(case, auth)
    if invalid:
        return result(invalid, {"INVALID_CONTRACT": "AI_SOURCE_REQUEST_INVALID", "DENY": "AI_SOURCE_NOT_ALLOWED",
                                "SOURCE_UNAVAILABLE": "AI_SOURCE_NOT_READY", "SOURCE_MISSING": "AI_SOURCE_NOT_FOUND",
                                "UNSUPPORTED": None}[invalid])
    if case["history_bound"]:
        prior += 1
    if (case["current_revisions"] != case["revisions"] or
            any(binding[k] != v for k, v in case["revisions"].items()) or
            case["recheck"]["principal"] != actor):
        return result("REVISION_MISMATCH", "AI_SOURCE_CONTEXT_MISMATCH")
    if not allowed(case["recheck"], auth, case["session_ref"], now):
        return result("REVOKED", "AI_SOURCE_NOT_ALLOWED")
    calls += 1
    if fault == "invalid-envelope":
        return result("INVALID_REPLY", "AI_RESPONSE_INVALID")
    if fault == "interrupted":
        return result("INTERRUPTED", "AI_SERVICE_UNAVAILABLE")
    visual = any(c["requires_visual_context"] for c in case["index"]["chunks"])
    return result("ALLOW", None)


def to_adapter(case):
    """نگاشت پیشنهادی برای تست آفلاین پس از غلبه بر کنترل‌های Backend؛ نام متدهای Python تیم AI را الزام نمی‌کند."""
    auth = case["prepare"]["authority"]
    p = auth["principal"]
    role, child, cls = p["effective_role"], p["selected_child_id"], p["selected_class_id"]
    kind = {"ClassShared": "CLASS_SHARED", "TeacherPrivate": "TEACHER_PRIVATE",
            "StudentPersonal": "STUDENT_PERSONAL"}[auth["kind"]]
    pins = [pin(x["source_id"], x["published_version"]) for x in auth["allowed_publications"]]
    claims = dict(actor_user_id=p["actor_user_id"], actor_role=role, actor_teacher_id=p["teacher_id"],
                  actor_student_id=p["student_id"], organization_id=p["organization_id"], school_id=None,
                  selected_class_id=cls, selected_child_id=child, authorized_child_ids=[child] if child else [],
                  allowed_class_ids=[cls] if cls else [], allowed_publication_ids=pins, allowed_source_types=[kind],
                  data_as_of_utc=auth["issued_at_utc"], general_knowledge_allowed=False,
                  organization_shared_enabled=False, class_grants=[], child_grants=[])
    if kind == "CLASS_SHARED":
        link = {"Teacher": "TeacherAssignment", "Student": "StudentEnrollment",
                "Parent": "ChildEnrollment", "Manager": "ManagerScope"}[role]
        grant = dict(class_id=cls, organization_id=p["organization_id"], school_id=None, relationship=link,
                     status="ACTIVE", student_id=child if role == "Parent" else p["student_id"])
        if role == "Parent":
            claims["child_grants"].append(dict(child_id=child, relationship_status="ACTIVE",
                                               class_grants=[grant], allowed_publication_ids=pins))
        else:
            claims["class_grants"].append(grant)
    return claims


def test_exchange(case):
    """بازسازی پیام‌های دو جهت با ساعت و شناسهٔ مصنوعی؛ تولید زنده یا فراخوانی Provider انجام نمی‌شود."""
    import uuid
    claims = to_adapter(case)
    index = case["index"]
    b = case["prepare"]["binding"]
    authority = case["prepare"]["authority"]
    pub, = authority["publications"]
    file = pub["versions"][-1]
    require(claims["allowed_publication_ids"] == [index["publications"][0]["publication_id"]], "pin")
    require(claims["allowed_source_types"] == [index["publications"][0]["visibility"]], "visibility")
    if claims["actor_role"] == "Parent":
        child, = claims["child_grants"]
        require(child["class_grants"][0]["student_id"] == claims["selected_child_id"], "child")
    evidence = [dict(source_id=pub["source_id"], published_version=pub["published_version"],
                     file_id=file["file_id"], sha256=file["sha256"], index_revision=str(index["revision"]),
                     extracted_text_sha256=digest(case["file_ledger"][-1]["utf8Text"]),
                     chunk_id=c["chunk_id"], chunk_sha256=digest(c["content"]), page=c["page_start"],
                     requires_visual_context=c["requires_visual_context"]) for c in index["chunks"]]
    stream = b["mode"] == "stream"
    packets = []
    for sequence, stage in enumerate(["prepare", "consume"] + (["next"] if stream else [])):
        request_id = str(uuid.uuid5(uuid.UUID(b["correlation_id"]), stage)) if sequence else b["request_id"]
        binding = dict(b, operation=stage, request_id=request_id, sequence=sequence)
        request = dict(binding=binding, authority=authority, question=case["question"] if sequence == 1 else None,
                       evidence=evidence if sequence else [])
        state = "ready" if not sequence else "delta" if sequence == 1 and stream else "done"
        response = dict(binding=binding, state=state, text="قطعهٔ مصنوعی" if sequence else None, evidence=evidence)
        REQUEST.validate(request)
        RESPONSE.validate(response)
        packets.append(dict(request=request, response=response))
    return dict(claims=claims, packets=packets)


def validate_examples():
    examples = HERE / "examples"
    reference = load(examples / "chat-consume-request.json")
    for path in examples.glob("*.json"):
        item = load(path)
        key = path.stem
        require(path.stat().st_size <= 1048576, key)
        if key.endswith("-error"):
            ERROR.validate(item)
        elif key.endswith("-response"):
            RESPONSE.validate(item)
            req = load(examples / key.replace("-response", "-request.json"))
            require(req["binding"] == item["binding"], key)
            if req["evidence"]:
                require(req["evidence"] == item["evidence"], key)
        elif key == "invalid-request":
            require(not REQUEST.is_valid(item), key)
        else:
            REQUEST.validate(item)
            if key == "unauthorized-scope":
                require(item["authority"]["principal"] != reference["authority"]["principal"], key)
            elif key == "expired-authority":
                require(instant(item["authority"]["expires_at_utc"]) <= instant("2026-12-11T08:01:00Z"), key)
            elif key == "revision-mismatch":
                require(item["binding"]["authorization_revision"] != reference["binding"]["authorization_revision"], key)


def main():
    validate(load(ROOT / "AI_SCOPED_WIRE_OPENAPI.json"))
    validate_examples()
    oracle = load(ROOT / "JOINT_ACCEPTANCE_ORACLE.json")["cases"]
    rows = (HERE / "cases.jsonl").read_text(encoding="utf-8").splitlines()
    with (ROOT / "JOINT_ACCEPTANCE_CASE_MATRIX.csv").open(encoding="utf-8-sig", newline="") as stream:
        matrix = list(csv.DictReader(stream))
    require(len(rows) == len(oracle) == len(matrix) == 124, "coverage")
    ids, modes, outcomes = set(), Counter(), Counter()
    for i, (line, reference, row) in enumerate(zip(rows, oracle, matrix), 1):
        case = json.loads(line, object_pairs_hook=unique)
        CONTAINER.validate(case)
        key = case["fixture_id"]
        mode = case["prepare"]["binding"]["mode"]
        require(key not in ids and key == reference["fixture_id"] and reference["line"] == i, key)
        require(all(row[k] == (str(v) if v is not None else "") for k, v in reference.items()), key)
        ids.add(key)
        modes[case["scenario_id"], case["variant"], mode] += 1
        require(key == "-".join((case["scenario_id"], case["variant"], mode)), key)
        actual = simulate(case)
        require(actual == case["expected"] == {k: reference[k] for k in actual}, key + ": " + str(actual))
        if actual["decision"] == "ALLOW":
            exchange = test_exchange(case)
            require(len(exchange["packets"]) == (3 if mode == "stream" else 2), key)
        outcomes[actual["decision"]] += 1
    require(all(v == 1 and modes[s, t, "chat"] == modes[s, t, "stream"] for (s, t, m), v in modes.items()), "pair")
    print(json.dumps(dict(schema_valid=len(ids), paired=len(modes)//2, oracle_matches=sum(outcomes.values()),
                          decisions=outcomes, live_acceptance="NOT_RUN"), sort_keys=True))


if __name__ == "__main__":
    main()
