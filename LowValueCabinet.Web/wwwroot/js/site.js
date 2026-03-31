(function () {
    const lastFormStorageKey = "lvc_debug_last_form_submit";
    let isDebugPanelEnabledBySystem = document.body?.dataset?.debugPanelEnabled === "true";

    // 系统级总开关关闭时，前端调试面板强制失效。
    if (!isDebugPanelEnabledBySystem) {
        sessionStorage.removeItem(lastFormStorageKey);
    }

    const maxRows = 120;
    const rowStore = [];
    let onlyProblemMode = false;
    let panelInitialized = false;

    const panel = document.createElement("div");
    panel.id = "lvc-debug-panel";
    panel.style.position = "fixed";
    panel.style.right = "12px";
    panel.style.bottom = "12px";
    panel.style.width = "560px";
    panel.style.maxWidth = "96vw";
    panel.style.maxHeight = "56vh";
    panel.style.zIndex = "99999";
    panel.style.border = "1px solid #1f2937";
    panel.style.borderRadius = "10px";
    panel.style.boxShadow = "0 12px 30px rgba(0, 0, 0, 0.35)";
    panel.style.background = "#0f172a";
    panel.style.color = "#e2e8f0";
    panel.style.fontSize = "12px";
    panel.style.fontFamily = "ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, Liberation Mono, Courier New, monospace";

    const header = document.createElement("div");
    header.style.display = "flex";
    header.style.justifyContent = "space-between";
    header.style.alignItems = "center";
    header.style.padding = "8px 10px";
    header.style.borderBottom = "1px solid #1f2937";

    const title = document.createElement("div");
    title.textContent = "请求调试窗口（系统开关）";
    title.style.fontWeight = "700";
    title.style.color = "#93c5fd";

    const actions = document.createElement("div");
    actions.style.display = "flex";
    actions.style.gap = "8px";

    function createHeaderButton(text) {
        const button = document.createElement("button");
        button.type = "button";
        button.textContent = text;
        button.style.border = "1px solid #334155";
        button.style.background = "#1e293b";
        button.style.color = "#e2e8f0";
        button.style.borderRadius = "6px";
        button.style.padding = "2px 8px";
        button.style.cursor = "pointer";
        return button;
    }

    const filterButton = createHeaderButton("仅问题: 关");
    const clearButton = createHeaderButton("清空");
    const closeButton = createHeaderButton("关闭");

    actions.appendChild(filterButton);
    actions.appendChild(clearButton);
    actions.appendChild(closeButton);
    header.appendChild(title);
    header.appendChild(actions);

    const hint = document.createElement("div");
    hint.style.padding = "6px 10px";
    hint.style.borderBottom = "1px solid #1f2937";
    hint.style.color = "#cbd5e1";
    hint.textContent = "显示 FORM/FETCH/XHR 请求，按“仅问题”可只看失败请求。关闭：配置中心 -> 系统配置 -> 请求调试窗口开关。";

    const body = document.createElement("div");
    body.style.padding = "8px";
    body.style.overflow = "auto";
    body.style.maxHeight = "calc(56vh - 74px)";

    panel.appendChild(header);
    panel.appendChild(hint);
    panel.appendChild(body);

    function truncate(value, length) {
        if (value == null) {
            return "";
        }

        const text = String(value);
        if (text.length <= length) {
            return text;
        }

        return text.slice(0, length) + "...";
    }

    function getLevelTheme(level) {
        switch (level) {
            case "ERROR":
                return { label: "ERROR", color: "#f87171" };
            case "WARN":
                return { label: "WARN", color: "#fbbf24" };
            case "OK":
                return { label: "OK", color: "#34d399" };
            case "FORM":
                return { label: "FORM", color: "#a78bfa" };
            case "FETCH":
                return { label: "FETCH", color: "#67e8f9" };
            case "XHR":
                return { label: "XHR", color: "#f59e0b" };
            default:
                return { label: level, color: "#93c5fd" };
        }
    }

    function toDisplayUrl(rawUrl) {
        if (!rawUrl) {
            return "-";
        }

        try {
            const parsed = new URL(String(rawUrl), window.location.origin);
            const text = parsed.origin === window.location.origin
                ? `${parsed.pathname}${parsed.search}`
                : `${parsed.origin}${parsed.pathname}${parsed.search}`;
            return truncate(text, 160);
        } catch {
            return truncate(String(rawUrl), 160);
        }
    }

    function applyOnlyProblemFilter() {
        for (const row of rowStore) {
            if (!onlyProblemMode) {
                row.style.display = "block";
                continue;
            }

            row.style.display = row.dataset.problem === "1" ? "block" : "none";
        }
    }

    function appendRow(level, summary, detail, options) {
        if (!isDebugPanelEnabledBySystem) {
            return;
        }

        const time = new Date().toLocaleTimeString("zh-CN", { hour12: false });
        const theme = getLevelTheme(level);
        const row = document.createElement("div");
        row.style.padding = "7px 8px";
        row.style.border = "1px solid #1e293b";
        row.style.borderLeft = `3px solid ${theme.color}`;
        row.style.borderRadius = "6px";
        row.style.marginBottom = "6px";
        row.style.background = "#111827";

        const isProblem = options?.problem === true || level === "WARN" || level === "ERROR";
        row.dataset.problem = isProblem ? "1" : "0";

        const topLine = document.createElement("div");
        topLine.style.display = "flex";
        topLine.style.justifyContent = "space-between";
        topLine.style.alignItems = "center";

        const badge = document.createElement("span");
        badge.textContent = theme.label;
        badge.style.display = "inline-block";
        badge.style.padding = "1px 6px";
        badge.style.borderRadius = "999px";
        badge.style.border = `1px solid ${theme.color}`;
        badge.style.color = theme.color;
        badge.style.fontWeight = "700";
        badge.style.fontSize = "10px";

        const timeText = document.createElement("span");
        timeText.textContent = time;
        timeText.style.color = "#94a3b8";

        topLine.appendChild(badge);
        topLine.appendChild(timeText);

        const summaryLine = document.createElement("div");
        summaryLine.textContent = summary;
        summaryLine.style.whiteSpace = "pre-wrap";
        summaryLine.style.marginTop = "4px";
        summaryLine.style.color = "#e2e8f0";

        row.appendChild(topLine);
        row.appendChild(summaryLine);

        if (detail) {
            const detailLine = document.createElement("div");
            detailLine.textContent = detail;
            detailLine.style.color = "#94a3b8";
            detailLine.style.marginTop = "4px";
            detailLine.style.whiteSpace = "pre-wrap";
            row.appendChild(detailLine);
        }

        body.prepend(row);
        rowStore.unshift(row);

        if (rowStore.length > maxRows) {
            const removed = rowStore.pop();
            if (removed) {
                removed.remove();
            }
        }

        applyOnlyProblemFilter();
    }

    filterButton.addEventListener("click", function () {
        onlyProblemMode = !onlyProblemMode;
        filterButton.textContent = onlyProblemMode ? "仅问题: 开" : "仅问题: 关";
        applyOnlyProblemFilter();
    });

    clearButton.addEventListener("click", function () {
        rowStore.length = 0;
        body.innerHTML = "";
    });

    closeButton.addEventListener("click", function () {
        panel.style.display = "none";
    });

    function initPanel() {
        if (!isDebugPanelEnabledBySystem) {
            return;
        }

        if (!document.body.contains(panel)) {
            document.body.appendChild(panel);
        }

        panel.style.display = "block";
        if (panelInitialized) {
            return;
        }

        panelInitialized = true;
        appendRow("PAGE", `页面: ${window.location.pathname}${window.location.search}`, "调试模式已开启");

        const previousFormSubmit = sessionStorage.getItem(lastFormStorageKey);
        if (previousFormSubmit) {
            appendRow("FORM", "上一跳表单提交", previousFormSubmit);
            sessionStorage.removeItem(lastFormStorageKey);
        }
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initPanel);
    } else {
        initPanel();
    }

    window.addEventListener("lvc-debug-panel-system-toggle", function (event) {
        const enabled = event?.detail?.enabled === true;
        isDebugPanelEnabledBySystem = enabled;

        if (document.body) {
            document.body.dataset.debugPanelEnabled = enabled ? "true" : "false";
        }

        if (!enabled) {
            sessionStorage.removeItem(lastFormStorageKey);
            panelInitialized = false;
            rowStore.length = 0;
            body.innerHTML = "";
            if (document.body.contains(panel)) {
                panel.remove();
            }
            return;
        }

        initPanel();
    });

    window.addEventListener("lvc:page-loaded", function () {
        const enabled = document.body?.dataset?.debugPanelEnabled === "true";
        window.dispatchEvent(new CustomEvent("lvc-debug-panel-system-toggle", {
            detail: { enabled: enabled }
        }));

        if (enabled) {
            appendRow("PAGE", `页面: ${window.location.pathname}${window.location.search}`, "页面级刷新完成");
        }
    });

    function summarizeFormData(formData) {
        const items = [];

        for (const entry of formData.entries()) {
            const key = entry[0];
            const normalizedKey = String(key).toLowerCase();
            const shouldMask =
                key === "__RequestVerificationToken" ||
                normalizedKey.includes("password") ||
                normalizedKey.includes("pwd") ||
                normalizedKey.includes("secret") ||
                normalizedKey.includes("token") ||
                normalizedKey.includes("apikey") ||
                normalizedKey.includes("api_key");
            const value = shouldMask ? "***" : truncate(entry[1], 80);
            items.push(`${key}=${value}`);
            if (items.length >= 12) {
                break;
            }
        }

        return items.join("&");
    }

    document.addEventListener(
        "submit",
        function (event) {
            if (!(event.target instanceof HTMLFormElement)) {
                return;
            }

            if (!isDebugPanelEnabledBySystem) {
                return;
            }

            const form = event.target;
            const method = (form.method || "GET").toUpperCase();
            const action = toDisplayUrl(form.action || window.location.href);
            const payload = summarizeFormData(new FormData(form));

            appendRow("FORM", `${method} ${action}`, payload || "(空表单)");
            sessionStorage.setItem(lastFormStorageKey, `${method} ${action}${payload ? "\n" + payload : ""}`);
        },
        true
    );

    const originalFetch = window.fetch ? window.fetch.bind(window) : null;
    if (originalFetch) {
        window.fetch = async function (input, init) {
            const method = ((init && init.method) || (input instanceof Request ? input.method : "GET") || "GET").toUpperCase();
            const requestUrl = input instanceof Request ? input.url : String(input);
            const displayUrl = toDisplayUrl(requestUrl);
            const bodyPreview = init && typeof init.body === "string" ? truncate(init.body, 240) : "";
            const startedAt = performance.now();

            appendRow("FETCH", `${method} ${displayUrl}`, bodyPreview || "请求体: 无");

            try {
                const response = await originalFetch(input, init);
                const elapsed = Math.round(performance.now() - startedAt);
                const requestId = response.headers.get("X-Debug-Request-Id") || "-";
                const controller = response.headers.get("X-Debug-Controller") || "-";
                const action = response.headers.get("X-Debug-Action") || "-";
                const level = response.status >= 500 ? "ERROR" : response.status >= 400 ? "WARN" : "OK";

                appendRow(
                    level,
                    `${method} ${displayUrl} -> ${response.status} (${elapsed}ms)`,
                    `处理: ${controller}.${action} | ReqId: ${requestId}`,
                    { problem: response.status >= 400 }
                );

                return response;
            } catch (error) {
                const elapsed = Math.round(performance.now() - startedAt);
                const message = error instanceof Error ? error.message : String(error);
                appendRow("ERROR", `${method} ${displayUrl} -> FAILED (${elapsed}ms)`, message, { problem: true });
                throw error;
            }
        };
    }

    const xhrOpen = XMLHttpRequest.prototype.open;
    const xhrSend = XMLHttpRequest.prototype.send;

    XMLHttpRequest.prototype.open = function (method, requestUrl) {
        this.__lvcDebug = {
            method: method,
            requestUrl: requestUrl,
            startTime: 0
        };

        return xhrOpen.apply(this, arguments);
    };

    XMLHttpRequest.prototype.send = function (bodyData) {
        if (this.__lvcDebug) {
            this.__lvcDebug.startTime = performance.now();
            const method = String(this.__lvcDebug.method || "GET").toUpperCase();
            const displayUrl = toDisplayUrl(String(this.__lvcDebug.requestUrl || ""));

            appendRow(
                "XHR",
                `${method} ${displayUrl}`,
                typeof bodyData === "string" ? truncate(bodyData, 240) : "请求体: binary/no-body"
            );

            this.addEventListener("loadend", () => {
                if (!this.__lvcDebug) {
                    return;
                }

                const elapsed = Math.round(performance.now() - this.__lvcDebug.startTime);
                const status = Number(this.status);
                const level = status >= 500 ? "ERROR" : status >= 400 ? "WARN" : "OK";

                appendRow(
                    level,
                    `${method} ${displayUrl} -> ${status} (${elapsed}ms)`,
                    `最终地址: ${toDisplayUrl(this.responseURL || "")}`,
                    { problem: status >= 400 }
                );
            });
        }

        return xhrSend.apply(this, arguments);
    };
})();
