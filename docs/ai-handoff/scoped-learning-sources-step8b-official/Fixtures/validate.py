"""اجرای آفلاین داده‌های مصنوعی؛ هیچ مسیر شبکه‌ای یا اعتبار زنده‌ای وجود ندارد."""
import base64
import csv
import uuid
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
        required = {"Parent": ["parent_child", "parent_selected_class"], "Teacher": ["teacher_assignment"],
                    "Manager": ["manager_class"], "Student": ["student_enrollment"]}
        if (state["relationships"] != required.get(p["effective_role"]) or
                p["effective_role"] == "Parent" and
                [pin(x["source_id"], x["published_version"]) for x in actual] != state["child_publications"]):
            return False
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
            asset["organization_id"] != (actor["organization_id"] if auth["kind"] == "ClassShared" else None) or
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
    proof = case["source_proof"]
    file = source["versions"][-1]
    raw = base64.b64decode(proof["file_bytes_base64"], validate=True)
    if (case["candidate_index_version"] != number or
            (proof["source_id"], proof["version"], proof["file_id"]) != (source_id, number, file["file_id"]) or
            len(raw) != file["size_bytes"] or hashlib.sha256(raw).hexdigest() != file["sha256"] or
            publication["data_as_of_utc"] != auth["issued_at_utc"]):
        return unavailable
    pg = case["paging"]
    page = case["test_page"]
    data = base64.b64decode(page["raw_base64"], validate=True)
    if (data != pg["page_data"].encode() or len(data) != page["byte_count"] or
            hashlib.sha256(data).hexdigest() != page["sha256"]):
        return unavailable
    if (not pg["complete"] or pg["more"] or len(data) > pg["limit"] or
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
                    scoped_provider_calls=calls if case["enabled"] else 0,
                    chat=chat, stream=stream, requires_visual_context=visual,
                    result="AI_REVIEW_REQUIRED" if decision == "UNSUPPORTED" else "OFFLINE_VECTOR")

    if not case["enabled"]:
        calls = 1  # فقط مسیر عمومی طبق رسید رسمی
        return result("DISABLED", "AI_FEATURE_DISABLED")
    if (case["header_test"] is not None or
            case["relationship_end_utc"] and now >= instant(case["relationship_end_utc"])):
        return result("DENY", "AI_SOURCE_NOT_ALLOWED")
    if not valid_binding(case):
        return result("INVALID_CONTRACT", "AI_SOURCE_REQUEST_INVALID")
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
    claims.update(schema_version="authorized-learning-source-context-v1", allowed_official_reference_ids=[])
    claims["allowed_publication_ids"] = [pin(x["source_id"], x["published_version"]) for x in case["trusted"]["allowed"]]
    if not case["trusted"]["relationships"]:
        claims.update(class_grants=[], allowed_class_ids=[], allowed_publication_ids=[])
    if claims["child_grants"]:
        child_grant = claims["child_grants"][0]
        child_grant["allowed_publication_ids"] = case["trusted"]["child_publications"]
        child_grant["allowed_official_reference_ids"] = []
        if case["relationship_end_utc"] and instant(case["clock"]) >= instant(case["relationship_end_utc"]):
            child_grant["class_grants"][0]["status"] = "INACTIVE"
    return claims


def test_exchange(case):
    """بازسازی پیام‌های دو جهت با ساعت و شناسهٔ مصنوعی؛ تولید زنده یا فراخوانی Provider انجام نمی‌شود."""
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



def valid_binding(case):
    a = case["prepare"]["authority"]
    p = a["principal"]
    rev = case["prepare"]["binding"]["snapshot_revision"]
    ref = digest("|".join(("scoped-v1.1", p["actor_user_id"], case["session_ref"], rev)))
    adapter = a["adapter"]
    private = a["kind"] != "ClassShared"
    return (adapter["session_binding_id"] == ref and
            adapter["effective_session_expires_at_utc"] == case["trusted"]["session_end"] and
            adapter["bindings"] == [
                dict(source_id=s["source_id"], published_version=s["published_version"], source_asset_id=s["source_id"],
                     publication_id=pin(s["source_id"], s["published_version"]),
                     source_version_ids=[pin(s["source_id"], f["number"]) for f in s["versions"]],
                     private_owner_user_id=s["owner_user_id"] if private else None,
                     private_organization_id=p["organization_id"] if private else None,
                     private_membership_id=p["membership_id"] if private else None,
                     private_learner_id=p["student_id"] if private else None) for s in a["publications"]])


def project(case):
    """کاندید ورودی آزمون، شامل مقادیر عمداً نامعتبر. این تابع هیچ اختیاری صادر نمی‌کند."""
    a = case["prepare"]["authority"]
    b = case["prepare"]["binding"]
    p, adapter = a["principal"], a["adapter"]
    selections = case["selectors"]
    principal = dict(user_id=p["actor_user_id"], session_id=adapter["session_binding_id"],
                     organization_id=p["organization_id"], membership_id=p["membership_id"],
                     role=p["effective_role"], class_id=p["selected_class_id"], student_id=p["student_id"],
                     selected_child_id=p["selected_child_id"])
    bindings = [dict(link, title=s["title"], published_at_utc=s["published_at_utc"], files=s["versions"])
                for link, s in zip(adapter["bindings"], a["publications"], strict=True)]
    record = dict(principal=principal, kind=a["kind"], issued_at_utc=a["issued_at_utc"], expires_at_utc=a["expires_at_utc"],
                  pins=[[s["source_id"], s["published_version"]] for s in a["allowed_publications"]],
                  effective_session_expires_at_utc=adapter["effective_session_expires_at_utc"],
                  claims=to_adapter(case), schools=[], bindings=bindings, **case["revisions"])
    actor = dict(userId=selections.get("userId", principal["user_id"]), role=selections.get("role", principal["role"]))
    if not case["trusted"]["role_active"]:
        actor["role"] = "Personal"
    scope = dict(organizationId=selections.get("organizationId", principal["organization_id"]),
                 classId=selections.get("classId", principal["class_id"]),
                 studentId=selections.get("childId", principal["selected_child_id"] or principal["student_id"]))
    body = dict(requestId=b["request_id"], correlationId=b["correlation_id"],
                conversationId=str(uuid.uuid5(uuid.UUID(b["correlation_id"]), "synthetic-conversation")),
                actor=actor, scope={k: v for k, v in scope.items() if v is not None},
                message=dict(text=case["question"], language="fa"), context={}, history=[])
    return dict(case_id=case["case_id"], mode=b["mode"], record_candidate=record, body_candidate=body,
                test_header=case["header_test"], fixture_id=case["fixture_id"])


def check_one(case):
    CONTAINER.validate(case)
    key = case["case_id"]
    require(valid_binding(case), key)
    actual = simulate(case)
    require(actual == case["expected"], key + " " + str(actual))
    mode = case["prepare"]["binding"]["mode"]
    require(key.endswith("/" + mode.title()), key)
    if actual["decision"] == "ALLOW":
        exchange = test_exchange(case)
        require(len(exchange["packets"]) == (3 if mode == "stream" else 2), key)
    return actual


def field_check(item, case, models):
    # تطبیق نام فیلدهای مرز Python از AST بسته. اعتبارسنجی Pydantic بر عهدهٔ تیم AI می‌ماند.
    def check(name, values):
        schema = models[name]
        require(set(schema["required"]) <= set(values) <= set(schema["fields"]), name)
    record = item["record_candidate"]
    check("Step7ReadRecord", record)
    check("Step7Principal", record["principal"])
    claims = record["claims"]
    check("AuthorizedLearningSourceContextV1", claims)
    for grant in claims["class_grants"]:
        check("ClassGrantV1", grant)
    for child in claims["child_grants"]:
        check("ChildSourceGrantV1", child)
        for grant in child["class_grants"]:
            check("ClassGrantV1", grant)
    for binding in record["bindings"]:
        check("Step7SourceBinding", binding)
        for f in binding["files"]:
            check("Step7FileVersion", f)
    proof = dict(case["source_proof"])
    proof["file_bytes"] = base64.b64decode(proof.pop("file_bytes_base64"), validate=True)
    check("Step7TextProof", proof)
    index = case["index"]
    check("Step7IndexProjection", dict(text_proofs=[proof], snapshot=index))
    check("SourceSnapshot", index)
    if INDEX.is_valid(index):
        for part, kind in (("assets", "Asset"), ("publications", "Publication"), ("versions", "Version"), ("chunks", "Chunk")):
            for entity in index[part]:
                check("LearningSource" + kind + "V1", entity)
                if part == "chunks":
                    check("LearningSourceCitationV1", entity["citation"])


def check_dotnet(rows):
    replay = load(HERE / "backend-replay.json")
    catalog = {c["case_id"]: c for c in rows}
    keys = set()
    for entry in replay["positive"]:
        key, packets = entry["case_id"], entry["packets"]
        require(key not in keys, key)
        keys.add(key)
        case = catalog[key]
        expect = test_exchange(case)["packets"]
        require(len(expect) == len(packets), key)
        correlation = packets[0]["request"]["binding"]["correlation_id"]
        ids = set()
        for packet, expected in zip(packets, expect):
            req, res = packet["request"], packet["response"]
            REQUEST.validate(req)
            RESPONSE.validate(res)
            b = req["binding"]
            require(b["correlation_id"] == correlation and b["request_id"] not in ids, key)
            ids.add(b["request_id"])
            ref = expected["request"]
            ref["binding"].update(request_id=b["request_id"], correlation_id=correlation)
            require(ref == req and b == res["binding"] and res["state"] == expected["response"]["state"], key)
            require(res["evidence"] == expected["response"]["evidence"], key)
        require("".join(p["response"]["text"] or "" for p in packets) == "ok", key)
    require(keys == {k for k, c in catalog.items() if c["expected"]["decision"] == "ALLOW"}, "coverage")
    negative = set()
    for entry in replay["negative"]:
        key = entry["case_id"]
        require(key not in negative and key not in keys, key)
        negative.add(key)
        expected = catalog[key]["expected"]
        require(entry["code"] == expected["error"] and entry["consume"] == expected["scoped_provider_calls"], key)
        require(not entry["done"] and entry["delivered_deltas"] == int(
            expected["decision"] == "INTERRUPTED" and key.endswith("/Stream")), key)
    require(len(negative) == 42, "denials")
    return len(keys), len(negative)


def mutation_checks(rows):
    from copy import deepcopy
    seed = next(c for c in rows if c["variant"] == "parent-class")
    changes = [
        ("recheck.membership_active", False), ("recheck.role_active", False), ("recheck.current_children", []),
        ("recheck.allowed", []), ("recheck.child_publications", []), ("trusted.relationships", []),
        ("recheck.safety_approved", False), ("recheck.publication_active", False), ("recheck.session_active", False),
        ("current_revisions.authorization_revision", "e"*64), ("current_revisions.content_revision", "e"*64),
        ("current_revisions.snapshot_revision", "e"*64), ("prepare.authority.adapter.session_binding_id", "e"*64),
        ("prepare.authority.adapter.bindings.0.private_owner_user_id", seed["session_ref"]),
        ("source_proof.file_bytes_base64", "YQ=="), ("index.chunks.0.citation.uploaded_by_role", "Manager"),
        ("test_page.byte_count", 0), ("paging.more", True), ("index.chunks.0.citation.page_start", 99),
        ("candidate_index_version", 1), ("clock", seed["prepare"]["authority"]["expires_at_utc"])]
    for path, replacement in changes:
        case = deepcopy(seed)
        target = case
        keys = path.split(".")
        for key in keys[:-1]:
            target = target[int(key) if isinstance(target, list) else key]
        require(target[keys[-1]] != replacement, path)
        target[keys[-1]] = replacement
        actual = simulate(case)
        require(actual["decision"] != "ALLOW" and actual["provider_calls"] == 0, path)
    return len(changes)


def main():
    validate(load(ROOT / "AI_SCOPED_WIRE_OPENAPI.json"))
    validate_examples()
    rows = [json.loads(s, object_pairs_hook=unique) for s in (HERE / "cases.jsonl").read_text(encoding="utf-8").splitlines()]
    extras = load(HERE / "supplemental.json")
    inputs = [json.loads(s, object_pairs_hook=unique) for s in (HERE / "adapter-inputs.jsonl").read_text(encoding="utf-8").splitlines()]
    oracle = load(ROOT / "JOINT_ACCEPTANCE_ORACLE.json")
    with (ROOT / "JOINT_ACCEPTANCE_124_CASES_MATRIX.csv").open(encoding="utf-8-sig", newline="") as stream:
        matrix = list(csv.DictReader(stream))
    with (ROOT / "AI_BLOCKED_122_CASES_ANALYSIS.csv").open(encoding="utf-8-sig", newline="") as stream:
        blocked = list(csv.DictReader(stream))
    require(len(rows) == len(matrix) == len(oracle["cases"]) == 124, "coverage")
    require(len(extras) == 10 and len(blocked) == 122 and
            blocked == [r for r in matrix if r["previous_result"] == "BLOCKED"], "blocked")
    inventory = load(HERE / "ai-field-inventory.json")["types"]
    ids, modes, outcomes = set(), Counter(), Counter()
    for i, (case, item, ref) in enumerate(zip(rows + extras, inputs, oracle["cases"] + oracle["supplemental"], strict=True)):
        key = case["case_id"]
        mode = case["prepare"]["binding"]["mode"]
        require(key not in ids and key == item["case_id"] == ref["case_id"] and project(case) == item, key)
        ids.add(key)
        modes[case["scenario_id"], case["variant"], mode] += 1
        field_check(item, case, inventory)
        actual = check_one(case)
        require(actual == ref["expected"], key)
        if i < 124:
            row = matrix[i]
            require(key == row["case_id"] and row["route"].lower() == mode and
                    row["decision"] == actual["decision"] and row["expected_result"] == actual[mode] and
                    int(row["provider_calls"]) == actual["provider_calls"] and
                    row["exact_blocker"].split() == ref["blocker_codes"] and row["final_status"] == ref["final_status"], key)
        outcomes[actual["decision"]] += 1
    require(all(v == 1 and modes[s, t, "chat"] == modes[s, t, "stream"] for (s, t, m), v in modes.items()), "pair")
    for group in ("PARENT", "MANAGER"):
        selected = load(ROOT / (group + "_CLASS_SHARED_FIXTURES.json"))["fixtures"]
        require(selected and selected == [x for x in rows + extras if x["case_id"] in {c["case_id"] for c in selected}], group)
    print(json.dumps(dict(dotnet_replay=check_dotnet(rows + extras), mutations=mutation_checks(rows), schema_valid=len(ids), paired=len(modes)//2, oracle_matches=sum(outcomes.values()),
                          decisions=outcomes, live_acceptance="NOT_RUN"), sort_keys=True))


if __name__ == "__main__":
    main()
