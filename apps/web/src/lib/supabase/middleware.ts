import { createServerClient, type CookieOptions } from '@supabase/ssr';
import { NextRequest, NextResponse } from 'next/server';
import { safeNext } from '@/lib/safe-redirect';

export async function updateSession(request: NextRequest): Promise<NextResponse> {
  // Defense-in-depth: exempt login and auth callback regardless of matcher
  if (
    request.nextUrl.pathname.startsWith('/login') ||
    request.nextUrl.pathname.startsWith('/auth/callback')
  ) {
    return NextResponse.next();
  }

  let response = NextResponse.next({
    request: {
      headers: new Headers(request.headers),
    },
  });

  const supabase = createServerClient(
    process.env.NEXT_PUBLIC_SUPABASE_URL!,
    process.env.NEXT_PUBLIC_SUPABASE_ANON_KEY!,
    {
      cookies: {
        getAll: () => request.cookies.getAll(),
        setAll: (cookieList: { name: string; value: string; options: CookieOptions }[]) => {
          cookieList.forEach(({ name, value, options }) => {
            request.cookies.set(name, value);
            response.cookies.set(name, value, options);
          });
        },
      },
    },
  );

  const {
    data: { user },
  } = await supabase.auth.getUser();

  if (!user) {
    // safeNext validates the pathname before embedding it in a redirect URL
    // (defense-in-depth: request.nextUrl.pathname is server-normalized but we
    // validate anyway to close the sink in the chained callback flow)
    const safePath = safeNext(request.nextUrl.pathname);
    return NextResponse.redirect(
      new URL('/login?next=' + encodeURIComponent(safePath), request.url),
      { status: 307 },
    );
  }

  return response;
}
