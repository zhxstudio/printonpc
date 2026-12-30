"""Upload Fun to GitHub / Выложить Fun на GitHub.

    python github.py

Python 3.8+, no extra packages. Токен спрашивается при запуске и нигде не сохраняется.
"""
import base64
import ctypes
import datetime
import hashlib
import json
import os
import re
import ssl
import sys
import urllib.error
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
API = "https://api.github.com"
TOKEN_PAGE = "https://github.com/settings/tokens/new?scopes=public_repo&description=Fun"
RU = (ctypes.windll.kernel32.GetUserDefaultUILanguage() & 0x3FF) in (0x19, 0x22, 0x23, 0x3F)   # ru, uk, be, kk


def t(ru, en):
    return ru if RU else en



# Выкладывается только то, что перечислено здесь
FILES = ["README.md", "README.ru.md", ".gitignore", "build.bat", "github.py"]
FOLDERS = {"src": (".cs",), "setup": (".cs", ".py"), "assets": (".hdr", ".ico")}
RELEASE = ["FunSetup.exe", "Fun.exe"]


def secure_context():
    """Обычная проверка сертификатов, но без просроченных корневых из хранилища Windows:
    OpenSSL может выбрать такой вместо нового и решить, что просрочен сам сайт."""
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    now = datetime.datetime.now(datetime.timezone.utc).timestamp()
    for store in ("ROOT", "CA"):
        for der, kind, trust in ssl.enum_certificates(store):
            if kind != "x509_asn" or not (trust is True or ssl.Purpose.SERVER_AUTH.oid in trust):
                continue
            try:
                probe = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
                probe.load_verify_locations(cadata=der)
                info = probe.get_ca_certs()
                if info and ssl.cert_time_to_seconds(info[0]["notAfter"]) > now:
                    context.load_verify_locations(cadata=der)
            except (ssl.SSLError, ValueError):
                pass
    return context


CONTEXT = secure_context()


class ApiError(Exception):
    def __init__(self, code, message):
        super().__init__(t("GitHub ответил %s: %s", "GitHub said %s: %s") % (code, message))
        self.code = code


def call(token, method, url, body=None, raw=None):
    if url.startswith("/"):
        url = API + url
    headers = {
        "Authorization": "Bearer " + token,
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
        "User-Agent": "fun-uploader",
    }
    data = None
    if raw is not None:
        data, headers["Content-Type"] = raw, "application/octet-stream"
    elif body is not None:
        data, headers["Content-Type"] = json.dumps(body).encode("utf-8"), "application/json"
    request = urllib.request.Request(url, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(request, timeout=300, context=CONTEXT) as answer:
            text = answer.read()
            return json.loads(text) if text else None
    except urllib.error.HTTPError as e:
        try:
            info = json.loads(e.read())
            message = info.get("message", "")
            details = "; ".join(x.get("message", "") for x in info.get("errors", []) if isinstance(x, dict))
            message += (" (" + details + ")") if details else ""
        except ValueError:
            message = e.reason
        raise ApiError(e.code, message)


def find(token, url):
    """То же, что GET, но None, если такого нет."""
    try:
        return call(token, "GET", url)
    except ApiError as e:
        if e.code == 404:
            return None
        raise


def ask(question, default):
    return input("%s [%s]: " % (question, default)).strip() or default


def ask_token():
    print(t("Токен будет ВИДНО. Если показываешь экран в Zoom, сначала выключи показ.",
            "The token will be VISIBLE. Stop screen sharing first."))
    while True:
        token = input(t("Вставь токен (правая кнопка мыши или Ctrl+V) и нажми Enter: ",
                        "Paste the token (right click or Ctrl+V) and press Enter: ")).strip()
        if not token:
            return ""
        if re.fullmatch(r"(gh[a-z]_|github_pat_)[A-Za-z0-9_]{20,}", token):
            if sys.stdout.isatty():
                os.system("cls")        # убираем токен с экрана
            print(t("Токен принят: ", "Token accepted: ") + token[:4] + "..." + token[-4:])
            return token
        print(t("Это не похоже на токен: он начинается с ghp_ или github_pat_. Попробуй ещё раз.",
                "That doesn't look like a token: it starts with ghp_ or github_pat_. Try again."))


def read(path):
    with open(os.path.join(HERE, path), "rb") as f:
        return f.read()


def collect():
    found = [f for f in FILES if os.path.isfile(os.path.join(HERE, f))]
    for folder, kinds in FOLDERS.items():
        full = os.path.join(HERE, folder)
        if os.path.isdir(full):
            found += [folder + "/" + n for n in sorted(os.listdir(full)) if n.lower().endswith(kinds)]
    return found


def upload_sources(token, repo, branch, files, author):
    for path in files:
        data = read(path)
        url = "/repos/%s/contents/%s" % (repo, urllib.parse.quote(path))
        old = find(token, url + "?ref=" + urllib.parse.quote(branch))
        if old and old["sha"] == hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest():
            print(t("  без изменений  ", "  unchanged  ") + path)
            continue
        body = {
            "message": ("Update " if old else "Add ") + path,
            "content": base64.b64encode(data).decode("ascii"),
            "branch": branch,
            "committer": author,
            "author": author,
        }
        if old:
            body["sha"] = old["sha"]
        call(token, "PUT", url, body)
        print(t("  загружен       ", "  uploaded   ") + path)


def upload_release(token, repo, branch, tag):
    release = find(token, "/repos/%s/releases/tags/%s" % (repo, urllib.parse.quote(tag)))
    if release is None:
        release = call(token, "POST", "/repos/%s/releases" % repo, {
            "tag_name": tag,
            "target_commitish": branch,
            "name": "Fun " + tag,
            "body": "`FunSetup.exe` is the installer, `Fun.exe` runs without installing. Windows 10/11, 64-bit.\n\n"
                    "`FunSetup.exe` ставит программу, `Fun.exe` работает без установки. Windows 10/11, 64 бита.",
        })
    target = release["upload_url"].split("{")[0]
    for name in RELEASE:
        data = read(name)
        for asset in release.get("assets", []):
            if asset["name"] == name:       # этот же файл из прошлого запуска, заменяем новым
                call(token, "DELETE", "/repos/%s/releases/assets/%d" % (repo, asset["id"]))
        call(token, "POST", target + "?name=" + urllib.parse.quote(name), raw=data)
        print(t("  в релизе       %s (%.1f МБ)", "  released   %s (%.1f MB)") % (name, len(data) / 1048576))
    return release["html_url"]


def main():
    missing = [n for n in RELEASE if not os.path.isfile(os.path.join(HERE, n))]
    if missing:
        sys.exit(t("Нет файлов: %s. Сначала запусти build.bat.", "Missing files: %s. Run build.bat first.") % ", ".join(missing))

    token = os.environ.get("GITHUB_TOKEN", "").strip()
    if not token:
        print(t("Нужен токен GitHub. Сделать его можно тут:", "You need a GitHub token. Create one here:") + "\n  " + TOKEN_PAGE)
        token = ask_token()
    if not token:
        sys.exit(t("Без токена не получится.", "Can't continue without a token."))

    user = call(token, "GET", "/user")
    print(t("Вошли как ", "Signed in as ") + user["login"])
    # Служебный адрес GitHub, чтобы настоящая почта не попала в открытый доступ
    author = {"name": user["login"], "email": "%d+%s@users.noreply.github.com" % (user["id"], user["login"])}

    name = ask(t("Название репозитория", "Repository name"), "printonpc")
    if not re.fullmatch(r"[A-Za-z0-9._-]+", name):
        sys.exit(t("В названии можно только английские буквы, цифры, точку, дефис и _.", "Use only letters, digits, dots, dashes and _."))
    tag = ask(t("Версия", "Version"), "v1.0")
    if not re.fullmatch(r"[A-Za-z0-9._-]+", tag):
        sys.exit(t("Версия должна быть вроде v1.0", "The version should look like v1.0"))

    repo = user["login"] + "/" + name
    info = find(token, "/repos/" + repo)
    private = info["private"] if info else ask(t("Кто увидит: 1 = все, 2 = только ты", "Who can see it: 1 = everyone, 2 = only you"), "1") == "2"
    files = collect()

    print(t("\nБудет выложено в https://github.com/%s (%s, %s):", "\nReady to upload to https://github.com/%s (%s, %s):") % (
        repo, t("репозиторий уже есть, файлы обновятся", "already exists, files will be updated") if info else t("новый репозиторий", "new repository"),
        t("видишь только ты", "only you can see it") if private else t("видят ВСЕ", "visible to EVERYONE")))
    for f in files:
        print("  " + f)
    print(t("  релиз %s: %s", "  release %s: %s") % (tag, ", ".join(RELEASE)))
    if input(t("\nВыкладываем? Напиши да: ", "\nUpload? Type yes: ")).strip().lower() not in ("да", "yes", "y", "д"):
        sys.exit(t("Отменено, ничего не выложено.", "Cancelled, nothing was uploaded."))

    if info is None:
        info = call(token, "POST", "/user/repos", {
            "name": name, "private": private,
            "description": "Draw with liquid metal, glass and mercury on top of any Windows app",
        })
    branch = info.get("default_branch") or "main"
    upload_sources(token, repo, branch, files, author)
    link = upload_release(token, repo, branch, tag)
    print(t("\nГотово!\n  Репозиторий: https://github.com/%s\n  Скачать:     %s", "\nDone!\n  Repository: https://github.com/%s\n  Download:   %s") % (repo, link))


def run():
    try:
        main()
    except ApiError as e:
        hint = {
            401: t("Токен неправильный или просрочен.", "The token is wrong or expired."),
            403: t("У токена не хватает прав (нужно public_repo).", "The token needs the public_repo permission."),
        }.get(e.code, "")
        return "%s %s" % (e, hint)
    except urllib.error.URLError as e:
        return t("Нет связи с GitHub: %s", "Can't reach GitHub: %s") % e.reason
    except (KeyboardInterrupt, EOFError):
        return t("\nОтменено.", "\nCancelled.")
    except SystemExit as e:
        return e.code
    return None


if __name__ == "__main__":
    problem = run()
    if problem:
        print(problem)
    try:        # чтобы окно не закрылось сразу, если скрипт открыли двойным кликом
        input(t("\nEnter, чтобы закрыть", "\nPress Enter to close"))
    except (KeyboardInterrupt, EOFError):
        pass
    sys.exit(1 if problem else 0)
