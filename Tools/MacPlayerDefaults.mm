#import <Foundation/Foundation.h>

// AppKit decides whether to archive application state before Unity loads the
// scene. Even a non-restorable window incurs a synchronous WindowServer query
// on the first archive. Unity creates its own window and Tidehaven loads its
// own saves. Register a process-local fallback, leaving user defaults intact.
__attribute__((constructor)) static void configurePlayerDefaults()
{
    @autoreleasepool {
        NSArray<NSString *> *args = NSProcessInfo.processInfo.arguments;
        if ([args containsObject:@"-cityRenderQA"] &&
            [args containsObject:@"-trafficClockQA"] &&
            [args containsObject:@"-priorStreetHitch"]) return;

        [NSUserDefaults.standardUserDefaults registerDefaults:@{@"ApplePersistence": @(-1)}];
    }
}
