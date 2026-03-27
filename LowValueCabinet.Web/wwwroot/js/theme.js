/**
 * 主题切换与 UI 增强功能
 * 兼容低版本 Chrome（使用 ES5 语法）
 */
(function () {
    'use strict';

    var THEME_KEY = 'lowvalue-theme';
    var SIDEBAR_KEY = 'lowvalue-sidebar';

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
            if (theme === 'dark') {
                icon.textContent = 'light_mode';
            } else {
                icon.textContent = 'dark_mode';
            }
        }
    }

    /**
     * 切换主题
     */
    function toggleTheme() {
        var currentTheme = document.documentElement.getAttribute('data-theme');
        if (!currentTheme) {
            currentTheme = 'light';
        }

        var newTheme = currentTheme === 'dark' ? 'light' : 'dark';
        applyTheme(newTheme);
        setStoredTheme(newTheme);
    }

    /**
     * 检查系统主题偏好
     */
    function getSystemTheme() {
        if (window.matchMedia) {
            if (window.matchMedia('(prefers-color-scheme: dark)').matches) {
                return 'dark';
            }
        }
        return 'light';
    }

    /**
     * 初始化主题
     */
    function initTheme() {
        var storedTheme = getStoredTheme();
        var theme;

        if (storedTheme) {
            theme = storedTheme;
        } else {
            theme = getSystemTheme();
        }

        applyTheme(theme);
    }

    // ========================================
    // 侧边栏折叠功能
    // ========================================

    /**
     * 获取侧边栏折叠状态
     */
    function getSidebarState() {
        try {
            return localStorage.getItem(SIDEBAR_KEY) === 'collapsed';
        } catch (e) {
            return false;
        }
    }

    /**
     * 保存侧边栏状态
     */
    function setSidebarState(collapsed) {
        try {
            localStorage.setItem(SIDEBAR_KEY, collapsed ? 'collapsed' : 'expanded');
        } catch (e) {
            // 忽略存储错误
        }
    }

    /**
     * 切换侧边栏
     */
    function toggleSidebar() {
        var sidebar = document.querySelector('.sidebar');
        var mainContent = document.querySelector('.main-content');

        if (!sidebar) return;

        var isCollapsed = sidebar.classList.contains('collapsed');

        if (isCollapsed) {
            sidebar.classList.remove('collapsed');
            if (mainContent) mainContent.classList.remove('expanded');
            setSidebarState(false);
        } else {
            sidebar.classList.add('collapsed');
            if (mainContent) mainContent.classList.add('expanded');
            setSidebarState(true);
        }
    }

    /**
     * 初始化侧边栏状态
     */
    function initSidebar() {
        var collapsed = getSidebarState();
        if (collapsed) {
            var sidebar = document.querySelector('.sidebar');
            var mainContent = document.querySelector('.main-content');
            if (sidebar) sidebar.classList.add('collapsed');
            if (mainContent) mainContent.classList.add('expanded');
        }
    }

    // ========================================
    // 按钮涟漪效果
    // ========================================

    /**
     * 创建涟漪效果
     */
    function createRipple(event) {
        var button = event.currentTarget;

        // 移除已存在的涟漪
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

        // 动画结束后移除
        setTimeout(function () {
            if (ripple.parentNode) {
                ripple.remove();
            }
        }, 600);
    }

    /**
     * 初始化涟漪效果
     */
    function initRipple() {
        var buttons = document.querySelectorAll('.btn-primary, .btn-success');
        for (var i = 0; i < buttons.length; i++) {
            buttons[i].addEventListener('click', createRipple);
        }
    }

    // ========================================
    // 初始化
    // ========================================

    // 立即初始化主题（防止闪烁）
    initTheme();

    // DOM 加载完成后初始化其他功能
    function onDOMReady() {
        var currentTheme = document.documentElement.getAttribute('data-theme');
        updateThemeIcon(currentTheme || 'light');
        initSidebar();
        initRipple();

        // 绑定侧边栏切换按钮
        var sidebarToggle = document.getElementById('sidebar-toggle');
        if (sidebarToggle) {
            sidebarToggle.addEventListener('click', toggleSidebar);
        }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', onDOMReady);
    } else {
        onDOMReady();
    }

    // 暴露全局函数
    window.toggleTheme = toggleTheme;
    window.setTheme = applyTheme;
    window.toggleSidebar = toggleSidebar;

})();
