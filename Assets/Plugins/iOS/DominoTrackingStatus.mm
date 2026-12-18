#import <AppTrackingTransparency/AppTrackingTransparency.h>

extern "C" int DominoTrackingAuthorized()
{
    if (@available(iOS 14, *))
    {
        return ATTrackingManager.trackingAuthorizationStatus ==
            ATTrackingManagerAuthorizationStatusAuthorized;
    }
    return 0;
}
