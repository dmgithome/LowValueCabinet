/**
 * 主题切换与 UI 增强功能
 * 兼容低版本 Chrome（使用 ES5 语法）
 */
(function () {
    'use strict';

    var THEME_KEY = 'lowvalue-theme';
    var SIDEBAR_COOKIE_NAME = 'lvc_sidebar_desktop';
    var SIDEBAR_STATE_EXPANDED = 'expanded';
    var SIDEBAR_STATE_COLLAPSED = 'collapsed';
    var SIDEBAR_MOBILE_OPEN = 'open';
    var SIDEBAR_MOBILE_CLOSED = 'closed';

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

    /**
     * 获取存储的主题
     */
    function getStoredTheme() {
        try {
            return localStorage.getItem(THEME_KEY);
        } catch (e) {
            return null;
        }
    }

    /**
     * 存储主题设置
     */
    function setStoredTheme(theme) {
        try {
            localStorage.setItem(THEME_KEY, theme);
        } catch (e) {
            // 忽略存储错误
        }
    }

    /**
     * 应用主题
     */
    function applyTheme(theme) {
        document.documentElement.setAttribute('data-theme', theme);
        updateThemeIcon(theme);
    }

    /**
     * 更新主题切换按钮图标
     */
    function updateThemeIcon(theme) {
        var icon = document.getElementById('theme-icon');
        if (icon) {
            icon.className = 'material-symbols-outlined';
            icon.textContent = theme === 'dark' ? 'light_mode' : 'dark_mode';
        }
    }

    /**
     * 判断当前是否处于全屏状态
     */
    function isFullscreenActive() {
        return !!document.fullscreenElement;
    }

    /**
     * 同步全屏按钮状态
     */
    function updateFullscreenButton() {
        var button = document.getElementById('fullscreen-toggle');
        var icon = document.getElementById('fullscreen-icon');
        var isActive = isFullscreenActive();
        var title = isActive ? '退出全屏' : '进入全屏';

        if (button) {
            button.setAttribute('title', title);
            button.setAttribute('aria-label', title);
            button.setAttribute('aria-pressed', isActive ? 'true' : 'false');
        }

        if (icon) {
            icon.textContent = isActive ? 'fullscreen_exit' : 'fullscreen';
        }
    }

    /**
     * 切换全屏
     */
    function toggleFullscreen() {
        var root = document.documentElement;
        var action;

        if (isFullscreenActive()) {
            if (!document.exitFullscreen) {
                return;
            }
            action = document.exitFullscreen();
        } else {
            if (!root.requestFullscreen) {
                return;
            }
            action = root.requestFullscreen();
        }

        if (action && typeof action.then === 'function') {
            action
                .then(updateFullscreenButton)
                .catch(function (error) {
                    console.error('切换全屏失败', error);
                    updateFullscreenButton();
                });
            return;
        }

        updateFullscreenButton();
    }

    /**
     * 切换主题
     */
    function toggleTheme() {
        var currentTheme = document.documentElement.getAttribute('data-theme') || 'light';
        var newTheme = currentTheme === 'dark' ? 'light' : 'dark';
        applyTheme(newTheme);
        setStoredTheme(newTheme);
    }

    /**
     * 检查系统主题偏好
     */
    function getSystemTheme() {
        if (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) {
            return 'dark';
        }
        return 'light';
    }

    /**
     * 初始化主题
     */
    function initTheme() {
        var theme = getStoredTheme() || getSystemTheme();
        applyTheme(theme);
    }

    // ========================================
    // 侧边栏状态管理
    // ========================================

    function normalizeDesktopSidebarState(state) {
        return state === SIDEBAR_STATE_COLLAPSED
            ? SIDEBAR_STATE_COLLAPSED
            : SIDEBAR_STATE_EXPANDED;
    }

    function getDesktopSidebarState() {
        return normalizeDesktopSidebarState(
            document.documentElement.getAttribute('data-sidebar-desktop'));
    }

    function applyDesktopSidebarState(state) {
        document.documentElement.setAttribute(
            'data-sidebar-desktop',
            normalizeDesktopSidebarState(state));
        updateSidebarToggle();
    }

    function persistDesktopSidebarState(state) {
        var normalizedState = normalizeDesktopSidebarState(state);
        var cookie = SIDEBAR_COOKIE_NAME
            + '=' + encodeURIComponent(normalizedState)
            + '; path=/; max-age=31536000; samesite=lax';

        if (window.location && window.location.protocol === 'https:') {
            cookie += '; secure';
        }

        try {
            document.cookie = cookie;
        } catch (e) {
            // 忽略写入错误
        }
    }

    function getMobileSidebarState() {
        return document.documentElement.getAttribute('data-sidebar-mobile') === SIDEBAR_MOBILE_OPEN
            ? SIDEBAR_MOBILE_OPEN
            : SIDEBAR_MOBILE_CLOSED;
    }

    function setMobileSidebarState(state) {
        document.documentElement.setAttribute(
            'data-sidebar-mobile',
            state === SIDEBAR_MOBILE_OPEN ? SIDEBAR_MOBILE_OPEN : SIDEBAR_MOBILE_CLOSED);
    }

    function isMobileViewport() {
        return window.innerWidth < 992;
    }

    function updateSidebarToggle() {
        var sidebarToggle = document.getElementById('sidebar-toggle');
        if (!sidebarToggle) {
            return;
        }

        var title = getDesktopSidebarState() === SIDEBAR_STATE_COLLAPSED
            ? '展开侧边栏'
            : '折叠侧边栏';

        sidebarToggle.setAttribute('title', title);
        sidebarToggle.setAttribute('aria-label', title);
    }

    function closeMobileSidebar() {
        setMobileSidebarState(SIDEBAR_MOBILE_CLOSED);
    }

    function syncResponsiveSidebarState() {
        if (!isMobileViewport()) {
            closeMobileSidebar();
        }
    }

    function toggleSidebar() {
        if (isMobileViewport()) {
            if (getMobileSidebarState() === SIDEBAR_MOBILE_OPEN) {
                closeMobileSidebar();
            } else {
                setMobileSidebarState(SIDEBAR_MOBILE_OPEN);
            }
            return;
        }

        var nextState = getDesktopSidebarState() === SIDEBAR_STATE_COLLAPSED
            ? SIDEBAR_STATE_EXPANDED
            : SIDEBAR_STATE_COLLAPSED;

        applyDesktopSidebarState(nextState);
        persistDesktopSidebarState(nextState);
    }

    // ========================================
    // 按钮涟漪效果
    // ========================================

    function createRipple(button, event) {
        if (!button || !event) {
            return;
        }

        var existingRipple = button.querySelector('.ripple');
        if (existingRipple) {
            existingRipple.remove();
        }

        var ripple = document.createElement('span');
        ripple.className = 'ripple';

        var rect = button.getBoundingClientRect();
        var size = Math.max(rect.width, rect.height);
        var x = event.clientX - rect.left - size / 2;
        var y = event.clientY - rect.top - size / 2;

        ripple.style.width = size + 'px';
        ripple.style.height = size + 'px';
        ripple.style.left = x + 'px';
        ripple.style.top = y + 'px';

        button.appendChild(ripple);

        window.setTimeout(function () {
            if (ripple.parentNode) {
                ripple.remove();
            }
        }, 600);
    }

    function handleDelegatedClicks(event) {
        var overlay = event.target && event.target.id === 'sidebar-overlay'
            ? event.target
            : null;

        if (overlay) {
            closeMobileSidebar();
            return;
        }

        var rippleButton = findClosest(event.target, '.btn-primary, .btn-success');
        if (rippleButton) {
            createRipple(rippleButton, event);
        }

        var actionButton = findClosest(event.target, '[data-ui-action]');
        if (!actionButton) {
            return;
        }

        var action = actionButton.getAttribute('data-ui-action');
        if (action === 'toggle-theme') {
            event.preventDefault();
            toggleTheme();
            return;
        }

        if (action === 'toggle-sidebar') {
            event.preventDefault();
            toggleSidebar();
        }
    }

    function bindFullscreenButton() {
        var button = document.getElementById('fullscreen-toggle');
        if (!button || button.getAttribute('data-lvc-fullscreen-bound') === 'true') {
            return;
        }

        button.setAttribute('data-lvc-fullscreen-bound', 'true');
        button.addEventListener('click', function (event) {
            event.preventDefault();
            toggleFullscreen();
        });
    }

    function syncShellState() {
        var currentTheme = document.documentElement.getAttribute('data-theme') || 'light';
        updateThemeIcon(currentTheme);
        updateFullscreenButton();
        syncResponsiveSidebarState();
        updateSidebarToggle();
        bindFullscreenButton();
    }

    initTheme();
    applyDesktopSidebarState(getDesktopSidebarState());
    setMobileSidebarState(SIDEBAR_MOBILE_CLOSED);

    function bindGlobalUiListeners() {
        document.addEventListener('click', handleDelegatedClicks);
        document.addEventListener('fullscreenchange', updateFullscreenButton);
        document.addEventListener('fullscreenerror', updateFullscreenButton);
        window.addEventListener('resize', syncResponsiveSidebarState);
        window.addEventListener('orientationchange', syncResponsiveSidebarState);
    }

    function onDOMReady() {
        syncShellState();

        if (document.documentElement.getAttribute('data-lvc-ui-bound') === 'true') {
            return;
        }

        document.documentElement.setAttribute('data-lvc-ui-bound', 'true');

        if (window.lvcShell && typeof window.lvcShell.runWithoutCapture === 'function') {
            window.lvcShell.runWithoutCapture(bindGlobalUiListeners);
            return;
        }

        bindGlobalUiListeners();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', onDOMReady);
    } else {
        onDOMReady();
    }

    window.toggleTheme = toggleTheme;
    window.setTheme = applyTheme;
    window.toggleFullscreen = toggleFullscreen;
    window.toggleSidebar = toggleSidebar;
    window.lvcUi = {
        closeMobileSidebar: closeMobileSidebar,
        syncShellState: syncShellState,
        updateFullscreenButton: updateFullscreenButton
    };
})();
