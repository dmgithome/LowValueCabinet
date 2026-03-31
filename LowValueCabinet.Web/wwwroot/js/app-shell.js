(function () {
    'use strict';

    var PAGE_SCRIPT_CONTAINER_SELECTOR = '#lvc-page-scripts';
    var MAIN_CONTENT_SELECTOR = '.main-content';
    var SIDEBAR_SELECTOR = '#sidebar';
    var SIDEBAR_OVERLAY_SELECTOR = '#sidebar-overlay';
    var HTML_CONTENT_TYPE = 'text/html';
    var currentPageScope = null;
    var captureSuspended = 0;
    var latestNavigationToken = 0;
    var isNavigationInFlight = false;

    var originalSetTimeout = window.setTimeout.bind(window);
    var originalClearTimeout = window.clearTimeout.bind(window);
    var originalSetInterval = window.setInterval.bind(window);
    var originalClearInterval = window.clearInterval.bind(window);
    var originalAddEventListener = EventTarget.prototype.addEventListener;
    var originalRemoveEventListener = EventTarget.prototype.removeEventListener;

    function matchesSelector(element, selector) {
        if (!element || element.nodeType !== 1) {
            return false;
        }

        var matcher = element.matches
            || element.msMatchesSelector
            || element.webkitMatchesSelector;

        if (!matcher) {
            return false;
        }

        return matcher.call(element, selector);
    }

    function findClosest(element, selector) {
        var current = element;
        while (current && current !== document) {
            if (matchesSelector(current, selector)) {
                return current;
            }
            current = current.parentElement;
        }

        return null;
    }

    function suspendPageCapture(callback) {
        captureSuspended += 1;
        try {
            return callback();
        } finally {
            captureSuspended -= 1;
        }
    }

    function isPageCaptureEnabled() {
        return captureSuspended === 0 && currentPageScope !== null;
    }

    function createPageScope() {
        return {
            timeouts: [],
            intervals: [],
            listeners: [],
            cleanups: []
        };
    }

    function clearTrackedTimers(items, clearFn) {
        for (var i = 0; i < items.length; i += 1) {
            clearFn(items[i]);
        }
    }

    function removeTrackedListeners(items) {
        for (var i = 0; i < items.length; i += 1) {
            var item = items[i];
            try {
                originalRemoveEventListener.call(item.target, item.type, item.listener, item.options);
            } catch (error) {
                console.error('移除页面监听失败', error);
            }
        }
    }

    function runTrackedCleanups(items) {
        for (var i = 0; i < items.length; i += 1) {
            try {
                items[i]();
            } catch (error) {
                console.error('执行页面清理回调失败', error);
            }
        }
    }

    function cleanupCurrentPageScope() {
        if (!currentPageScope) {
            return;
        }

        var scope = currentPageScope;
        currentPageScope = null;

        suspendPageCapture(function () {
            clearTrackedTimers(scope.timeouts, originalClearTimeout);
            clearTrackedTimers(scope.intervals, originalClearInterval);
            removeTrackedListeners(scope.listeners);
            runTrackedCleanups(scope.cleanups);
        });
    }

    function startNewPageScope() {
        currentPageScope = createPageScope();
    }

    function registerPageCleanup(cleanup) {
        if (typeof cleanup !== 'function') {
            return;
        }

        if (!currentPageScope) {
            startNewPageScope();
        }

        currentPageScope.cleanups.push(cleanup);
    }

    window.setTimeout = function () {
        var timeoutId = originalSetTimeout.apply(window, arguments);
        if (isPageCaptureEnabled()) {
            currentPageScope.timeouts.push(timeoutId);
        }
        return timeoutId;
    };

    window.setInterval = function () {
        var intervalId = originalSetInterval.apply(window, arguments);
        if (isPageCaptureEnabled()) {
            currentPageScope.intervals.push(intervalId);
        }
        return intervalId;
    };

    EventTarget.prototype.addEventListener = function (type, listener, options) {
        originalAddEventListener.call(this, type, listener, options);

        if (!isPageCaptureEnabled() || !listener) {
            return;
        }

        currentPageScope.listeners.push({
            target: this,
            type: type,
            listener: listener,
            options: options
        });
    };

    function bindSubmenuToggles(root) {
        var scope = root || document;
        var links = scope.querySelectorAll('.nav-item.has-submenu > .nav-link');

        for (var i = 0; i < links.length; i += 1) {
            var link = links[i];
            if (link.getAttribute('data-submenu-bound') === 'true') {
                continue;
            }

            link.setAttribute('data-submenu-bound', 'true');
            link.addEventListener('click', function (event) {
                event.preventDefault();
                if (!this.parentElement || !this.nextElementSibling) {
                    return;
                }

                this.parentElement.classList.toggle('open');
                this.nextElementSibling.classList.toggle('show');
            });
        }
    }

    function initTableScrollHints(root) {
        var scope = root || document;
        var tables = scope.querySelectorAll('.table-responsive');

        for (var i = 0; i < tables.length; i += 1) {
            (function (element) {
                function checkScroll() {
                    if (element.scrollWidth > element.clientWidth) {
                        element.classList.add('is-scrollable');
                        if (element.scrollLeft + element.clientWidth >= element.scrollWidth - 2) {
                            element.classList.add('scrolled-end');
                        } else {
                            element.classList.remove('scrolled-end');
                        }
                    } else {
                        element.classList.remove('is-scrollable');
                        element.classList.remove('scrolled-end');
                    }
                }

                function scheduleCheck() {
                    window.requestAnimationFrame(checkScroll);
                }

                element.addEventListener('scroll', checkScroll);
                window.addEventListener('resize', scheduleCheck);
                window.addEventListener('orientationchange', scheduleCheck);

                if (window.ResizeObserver) {
                    var observer = new ResizeObserver(scheduleCheck);
                    observer.observe(element);
                    if (element.firstElementChild) {
                        observer.observe(element.firstElementChild);
                    }

                    registerPageCleanup(function () {
                        observer.disconnect();
                    });
                }

                checkScroll();
            })(tables[i]);
        }
    }

    function syncDynamicShellState() {
        bindSubmenuToggles(document);
        initTableScrollHints(document);

        if (window.lvcUi && typeof window.lvcUi.syncShellState === 'function') {
            window.lvcUi.syncShellState();
        }
    }

    function setNavigationBusy(isBusy) {
        isNavigationInFlight = isBusy === true;
        if (!document.body) {
            return;
        }

        document.body.setAttribute('data-navigation-busy', isNavigationInFlight ? 'true' : 'false');
    }

    function isModifiedNavigation(event) {
        return event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0;
    }

    function normalizeUrl(input) {
        return new URL(input, window.location.href);
    }

    function isSameOriginUrl(url) {
        return url.origin === window.location.origin;
    }

    function isHtmlLikeResponse(response) {
        var contentType = response.headers.get('content-type') || '';
        return contentType.toLowerCase().indexOf(HTML_CONTENT_TYPE) !== -1;
    }

    function isDownloadResponse(response) {
        var disposition = response.headers.get('content-disposition') || '';
        return disposition.toLowerCase().indexOf('attachment') !== -1;
    }

    function shouldHandleAnchor(anchor, event) {
        if (!anchor || !anchor.getAttribute) {
            return false;
        }

        if (isModifiedNavigation(event)) {
            return false;
        }

        if (anchor.hasAttribute('download')) {
            return false;
        }

        if (anchor.getAttribute('target') && anchor.getAttribute('target') !== '_self') {
            return false;
        }

        if (anchor.getAttribute('data-bs-toggle')) {
            return false;
        }

        var href = anchor.getAttribute('href');
        if (!href || href === '#' || href.indexOf('javascript:') === 0 || href.indexOf('mailto:') === 0 || href.indexOf('tel:') === 0) {
            return false;
        }

        var url = normalizeUrl(anchor.href);
        if (!isSameOriginUrl(url)) {
            return false;
        }

        if (url.hash && url.pathname === window.location.pathname && url.search === window.location.search) {
            return false;
        }

        return true;
    }

    function shouldHandleForm(form) {
        if (!form || !form.tagName) {
            return false;
        }

        var target = form.getAttribute('target');
        if (target && target !== '_self') {
            return false;
        }

        var action = form.getAttribute('action') || window.location.href;
        return isSameOriginUrl(normalizeUrl(action));
    }

    function cloneHeaders(headers) {
        var result = new Headers(headers || {});
        result.set('X-Lvc-Shell', 'true');
        return result;
    }

    function applyHistory(url, historyMode) {
        if (historyMode === 'replace') {
            history.replaceState({ lvcShell: true }, '', url);
            return;
        }

        if (historyMode === 'push') {
            history.pushState({ lvcShell: true }, '', url);
        }
    }

    function copyBodyState(nextDoc) {
        if (!document.body || !nextDoc.body) {
            return;
        }

        document.body.dataset.debugPanelEnabled = nextDoc.body.dataset.debugPanelEnabled || 'false';
    }

    function replaceShellRegion(selector, nextDoc) {
        var current = document.querySelector(selector);
        var next = nextDoc.querySelector(selector);

        if (!current || !next) {
            return;
        }

        current.replaceWith(next);
    }

    function dispatchShellEvent(name, detail) {
        var event;
        if (typeof CustomEvent === 'function') {
            event = new CustomEvent(name, { detail: detail });
        } else {
            event = document.createEvent('CustomEvent');
            event.initCustomEvent(name, false, false, detail);
        }

        window.dispatchEvent(event);
    }

    function executeScriptNode(container, source) {
        return new Promise(function (resolve, reject) {
            var script = document.createElement('script');
            var attributes = source.attributes;
            var i;

            for (i = 0; i < attributes.length; i += 1) {
                script.setAttribute(attributes[i].name, attributes[i].value);
            }

            function cleanup() {
                if (script.parentNode) {
                    script.parentNode.removeChild(script);
                }
            }

            if (source.src) {
                script.onload = function () {
                    cleanup();
                    resolve();
                };
                script.onerror = function (error) {
                    cleanup();
                    reject(error);
                };
                container.appendChild(script);
                return;
            }

            script.text = source.text || source.textContent || '';
            container.appendChild(script);
            cleanup();
            resolve();
        });
    }

    function executePageScripts() {
        var container = document.querySelector(PAGE_SCRIPT_CONTAINER_SELECTOR);
        if (!container) {
            return Promise.resolve();
        }

        var scripts = container.querySelectorAll('script');
        var chain = Promise.resolve();

        for (var i = 0; i < scripts.length; i += 1) {
            (function (source) {
                chain = chain.then(function () {
                    return executeScriptNode(container, source);
                });
            })(scripts[i]);
        }

        return chain;
    }

    function parseHtmlDocument(html) {
        var parser = new DOMParser();
        return parser.parseFromString(html, 'text/html');
    }

    function finalizeNavigation(targetUrl, historyMode, navigationKind) {
        if (navigationKind !== 'refresh') {
            window.scrollTo(0, 0);
        }

        dispatchShellEvent('lvc:page-loaded', {
            navigationKind: navigationKind,
            url: targetUrl
        });

        applyHistory(targetUrl, historyMode);
        setNavigationBusy(false);
    }

    function renderPageDocument(html, options) {
        var nextDoc = parseHtmlDocument(html);
        var targetUrl = options.targetUrl;
        var historyMode = options.historyMode;
        var navigationKind = options.navigationKind;

        cleanupCurrentPageScope();
        replaceShellRegion(SIDEBAR_SELECTOR, nextDoc);
        replaceShellRegion(SIDEBAR_OVERLAY_SELECTOR, nextDoc);
        replaceShellRegion(MAIN_CONTENT_SELECTOR, nextDoc);
        replaceShellRegion(PAGE_SCRIPT_CONTAINER_SELECTOR, nextDoc);
        copyBodyState(nextDoc);

        if (nextDoc.title) {
            document.title = nextDoc.title;
        }

        startNewPageScope();
        syncDynamicShellState();

        return executePageScripts()
            .then(function () {
                finalizeNavigation(targetUrl, historyMode, navigationKind);
            })
            .catch(function (error) {
                setNavigationBusy(false);
                console.error('执行页面脚本失败', error);
                throw error;
            });
    }

    function performHardNavigation(url) {
        window.location.href = url;
    }

    function fetchHtmlPage(url, requestInit) {
        var init = requestInit || {};
        init.credentials = 'same-origin';
        init.headers = cloneHeaders(init.headers);

        return fetch(url, init).then(function (response) {
            if (isDownloadResponse(response)) {
                performHardNavigation(response.url || url);
                throw new Error('检测到下载响应，已转为浏览器直接处理');
            }

            if (!isHtmlLikeResponse(response)) {
                performHardNavigation(response.url || url);
                throw new Error('检测到非 HTML 响应，已转为浏览器直接处理');
            }

            return response.text().then(function (html) {
                return {
                    html: html,
                    response: response
                };
            });
        });
    }

    function navigateWithinApp(url, options) {
        var settings = options || {};
        var navigationToken = latestNavigationToken + 1;
        latestNavigationToken = navigationToken;
        setNavigationBusy(true);

        return fetchHtmlPage(url, settings.requestInit)
            .then(function (result) {
                if (navigationToken !== latestNavigationToken) {
                    return null;
                }

                var finalUrl = result.response.url || normalizeUrl(url).href;
                var historyMode = settings.historyMode || 'push';

                return renderPageDocument(result.html, {
                    historyMode: historyMode,
                    navigationKind: settings.navigationKind || 'navigate',
                    targetUrl: finalUrl
                });
            })
            .catch(function (error) {
                if (navigationToken === latestNavigationToken) {
                    setNavigationBusy(false);
                }
                throw error;
            });
    }

    function refreshCurrentPage() {
        return navigateWithinApp(window.location.href, {
            historyMode: 'replace',
            navigationKind: 'refresh'
        });
    }

    function buildGetFormUrl(form, submitter) {
        var action = form.getAttribute('action') || window.location.href;
        var url = normalizeUrl(action);
        var formData = new FormData(form);

        if (submitter && submitter.name) {
            formData.append(submitter.name, submitter.value || '');
        }

        url.search = '';
        formData.forEach(function (value, key) {
            url.searchParams.append(key, value);
        });

        return url.href;
    }

    function buildPostFormRequest(form, submitter) {
        var formData = new FormData(form);
        if (submitter && submitter.name) {
            formData.append(submitter.name, submitter.value || '');
        }

        return {
            method: (form.getAttribute('method') || 'post').toUpperCase(),
            body: formData
        };
    }

    function submitFormWithinApp(form, submitter) {
        var method = (form.getAttribute('method') || 'get').toUpperCase();

        if (method === 'GET') {
            return navigateWithinApp(buildGetFormUrl(form, submitter), {
                historyMode: 'push',
                navigationKind: 'navigate'
            });
        }

        var action = form.getAttribute('action') || window.location.href;
        var requestInit = buildPostFormRequest(form, submitter);

        return navigateWithinApp(action, {
            historyMode: 'push',
            navigationKind: 'submit',
            requestInit: requestInit
        });
    }

    function handleDocumentClick(event) {
        if (event.defaultPrevented || isNavigationInFlight) {
            return;
        }

        var refreshButton = findClosest(event.target, '[data-ui-action="refresh-page"]');
        if (refreshButton) {
            event.preventDefault();
            refreshCurrentPage().catch(function (error) {
                console.error('页面刷新失败', error);
            });
            return;
        }

        var anchor = findClosest(event.target, 'a[href]');
        if (!shouldHandleAnchor(anchor, event)) {
            return;
        }

        event.preventDefault();
        navigateWithinApp(anchor.href, {
            historyMode: 'push',
            navigationKind: 'navigate'
        }).catch(function (error) {
            console.error('页面跳转失败', error);
        });
    }

    function shouldValidateForm(form, submitter) {
        if (form.noValidate) {
            return false;
        }

        if (submitter && submitter.formNoValidate) {
            return false;
        }

        return true;
    }

    function handleDocumentSubmit(event) {
        if (event.defaultPrevented || isNavigationInFlight) {
            return;
        }

        var form = event.target;
        if (!shouldHandleForm(form)) {
            return;
        }

        var submitter = event.submitter || null;
        if (shouldValidateForm(form, submitter) && typeof form.reportValidity === 'function' && !form.reportValidity()) {
            return;
        }

        event.preventDefault();
        submitFormWithinApp(form, submitter).catch(function (error) {
            console.error('表单提交失败', error);
        });
    }

    function handlePopState() {
        navigateWithinApp(window.location.href, {
            historyMode: 'none',
            navigationKind: 'history'
        }).catch(function (error) {
            console.error('历史记录回退失败', error);
        });
    }

    function initializeShellRuntime() {
        suspendPageCapture(function () {
            history.replaceState({ lvcShell: true }, '', window.location.href);
            document.addEventListener('click', handleDocumentClick);
            document.addEventListener('submit', handleDocumentSubmit);
            window.addEventListener('popstate', handlePopState);
        });

        startNewPageScope();
        syncDynamicShellState();
    }

    window.navigateWithinApp = navigateWithinApp;
    window.refreshCurrentPage = refreshCurrentPage;
    window.lvcShell = {
        navigate: navigateWithinApp,
        refresh: refreshCurrentPage,
        registerCleanup: registerPageCleanup,
        runWithoutCapture: suspendPageCapture
    };
    window.initTableScrollHints = initTableScrollHints;

    initializeShellRuntime();
})();
