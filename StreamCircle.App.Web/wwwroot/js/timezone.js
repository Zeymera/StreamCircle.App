window.timeZoneHelper = {
    getTimeZone: function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone;
    }, 
    setTimeZone: function (tz) {        
        // const data = {
        //     tz: tz            
        // };
        document.cookie = "StreamCircle.UserPreferences=" + tz + "; path=/";
    }
};