// Terminal JavaScript interop
window.terminalInterop = {
    scrollToBottom: function(elementId) {
        const element = document.getElementById(elementId);
        if (element) {
            element.scrollTop = element.scrollHeight;
        }
    },

    focusInput: function(elementId) {
        const element = document.getElementById(elementId);
        if (element) {
            element.focus();
        }
    },

    toggleFullscreen: function(element) {
        if (!document.fullscreenElement) {
            element.requestFullscreen().catch(err => {
                console.log(`Error attempting to enable fullscreen: ${err.message}`);
            });
        } else {
            document.exitFullscreen();
        }
    }
};
