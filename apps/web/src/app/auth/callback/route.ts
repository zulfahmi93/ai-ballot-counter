import { NextResponse } from 'next/server';
import { safeNext } from '@/lib/safe-redirect';

export async function GET(request: Request) {
  const url = new URL(request.url);
  const code = url.searchParams.get('code');
  const next = safeNext(url.searchParams.get('next'));

  if (code) {
    // Dynamic import so vi.mock factory fires after exchangeCodeForSession is initialized
    const { createClient } = await import('@/lib/supabase/server');
    const supabase = await createClient();
    const { error } = await supabase.auth.exchangeCodeForSession(code);

    if (error) {
      return NextResponse.redirect(new URL('/login?error=auth_failed', request.url), {
        status: 307,
      });
    }
  }

  return NextResponse.redirect(new URL(next, request.url), {
    status: 307,
  });
}
