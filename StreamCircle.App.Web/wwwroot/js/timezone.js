globalThis.timeZoneHelper = {
    getTimeZone: function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone;
    }, 
    setTimeZone: function (tz) {        
        document.cookie = "StreamCircle.UserPreferences=" + tz + "; path=/";
    }
};